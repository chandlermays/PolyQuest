/*---------------------------
| File: PlayerControlRules.cs
| Author: Chandler Mays
----------------------------*/
using UnityEngine;
//---------------------------------

namespace PolyQuest.Player
{
    /* ---------------------------------------------------------------------------------------------
     * Role: The rules that turn keys and mouse buttons into Player movement and camera angles.    *
     *       Plain C#: one Tick per frame in, one result out, so each rule is testable.            *
     *                                                                                             *
     * Responsibilities:                                                                           *
     *      - Movement keys: opposing keys resolve to the most recently pressed.                   *
     *      - Left press: a click under the pixel threshold, a camera-only orbit past it.          *
     *      - Right drag: the character follows the camera whenever it moves; standing, it only    *
     *        orbits. Q/E strafe like A/D (and so count as moving).                                *
     *      - Both buttons: run forward (as if W were held), so the character always follows;      *
     *        releasing one button hands over to the other's drag.                                 *
     *      - The camera's angle from behind wraps to +/-180, so turning back takes the short way. *
     *      - Q/E turn the character; during a left drag the camera stays still.                   *
     *      - After a left drag: moving turns the character to the camera (Case A); already        *
     *        moving, the camera waits, then swings back behind (Case B); Q/E swing it back.       *
     *      - Pitch stays where it was dragged; swinging back is horizontal only.                  *
     * ------------------------------------------------------------------------------------------- */
    public class PlayerControlRules
    {
        public enum DragMode
        {
            kNone,
            kLeft,
            kRight,
            kBoth
        }

        private enum CameraState
        {
            kBehind,
            kAway,
            kWaiting,
            kSwinging,
            kAligning
        }

        public struct Settings
        {
            public float DragThreshold;                         // pixels a press may move and still be a click
            public float LookSensitivity;                       // degrees per pixel of mouse movement while dragging
            public float PitchMin;
            public float PitchMax;
            public float TurnSpeed;                             // Q/E, degrees per second (the Player's)
            public float AlignTurnSpeed;                        // Case A, degrees per second; 0 = instant
            public float SwingWait;                             // Case B, seconds before swinging back
            public float SwingSpeed;                            // degrees per second the camera swings back
        }

        public struct Input
        {
            public bool Forward, Backward, Left, Right;         // W, S, A, D held
            public float Turn;                                  // Q -1, E +1
            public bool LeftButton, RightButton;                // mouse buttons held
            public bool PressAllowed;                           // false over UI: a new press there is ignored
            public Vector2 Cursor;                              // pixels
            public Vector2 LookDelta;                           // pixels moved this frame
            public float DeltaTime;
        }

        public struct Result
        {
            public Vector2 Move;                                // x strafe, y forward, each -1..1
            public float MoveBasisOffset;                       // degrees from the facing that Move is measured in (Case A)
            public float CharacterTurn;                         // degrees to turn the character this frame
            public float CameraYawOffset;                       // degrees the camera is from directly behind the character
            public float Pitch;
            public bool CursorLocked;
            public Vector2 CursorRestorePosition;
            public bool Clicked;
            public Vector2 ClickPosition;
            public DragMode Drag;
        }

        private const float kAligned = 0.01f;

        private Settings m_settings;
        private readonly DragGesture m_leftGesture = new();
        private readonly DragGesture m_rightGesture = new();
        private readonly OpposingKeys m_forwardBack = new();
        private readonly OpposingKeys m_leftRight = new();

        private bool m_leftWasHeld, m_rightWasHeld;
        private bool m_leftIgnored, m_rightIgnored;     // pressed over UI: ignored until released
        private DragMode m_drag = DragMode.kNone;
        private Vector2 m_dragStart;

        private CameraState m_camera = CameraState.kBehind;
        private float m_yawOffset;
        private float m_pitch;
        private float m_waited;

        public DragMode Drag => m_drag;
        public float CameraYawOffset => m_yawOffset;
        public float Pitch => m_pitch;

        /*-----------------------------------------------------------------------------
        | --- PlayerControlRules: Starts behind the character at a starting pitch --- |
        -----------------------------------------------------------------------------*/
        public PlayerControlRules(Settings settings, float startPitch)
        {
            m_settings = settings;
            m_pitch = Mathf.Clamp(startPitch, settings.PitchMin, settings.PitchMax);
        }

        public void SetSettings(Settings settings) => m_settings = settings;

        /*--------------------------------------------------------------------------------------
        | --- Tick: One frame of input in, the movement, turn and camera angles for it out --- |
        --------------------------------------------------------------------------------------*/
        public Result Tick(in Input input)
        {
            Result result = new Result();
            UpdateButtons(input, ref result);

            bool rightHeld = m_drag == DragMode.kRight || m_drag == DragMode.kBoth;
            bool qHeld = input.Turn < 0f, eHeld = input.Turn > 0f;

            // Both buttons count as holding W; with the right button held, Q/E strafe exactly like A/D
            bool forward = input.Forward || m_drag == DragMode.kBoth;
            result.Move = new Vector2(
                m_leftRight.Resolve(input.Left || (rightHeld && qHeld), input.Right || (rightHeld && eHeld)),
                m_forwardBack.Resolve(input.Backward, forward));
            bool moving = result.Move != Vector2.zero;

            // A left drag, or a right drag standing still, orbits the camera only; a right drag that moves follows it
            bool orbiting = m_drag == DragMode.kLeft || (m_drag == DragMode.kRight && !moving);
            bool following = m_drag == DragMode.kBoth || (m_drag == DragMode.kRight && moving);

            // Dragging turns the camera alone (orbiting) or the character and camera together (following)
            if (m_drag != DragMode.kNone)
            {
                Vector2 look = input.LookDelta * m_settings.LookSensitivity;
                m_pitch = Mathf.Clamp(m_pitch - look.y, m_settings.PitchMin, m_settings.PitchMax);
                if (orbiting)
                    m_yawOffset += look.x;
                else
                    result.CharacterTurn += look.x;
            }

            // Q/E turn the character unless the right button is held; the camera keeps its own direction while it does
            if (!rightHeld && !Mathf.Approximately(input.Turn, 0f))
            {
                float turn = input.Turn * m_settings.TurnSpeed * input.DeltaTime;
                result.CharacterTurn += turn;
                if (m_camera != CameraState.kBehind || orbiting)
                    m_yawOffset -= turn;
                if (m_drag == DragMode.kNone && m_camera != CameraState.kBehind)
                    m_camera = CameraState.kSwinging;       // Q/E after a release: the camera returns behind
            }

            m_yawOffset = Mathf.DeltaAngle(0f, m_yawOffset);    // the short way round, never more than half a turn

            // While orbiting, the camera is simply away from behind (any swing or alignment stops)
            if (orbiting)
                m_camera = Mathf.Abs(m_yawOffset) <= kAligned ? CameraState.kBehind : CameraState.kAway;
            else
                UpdateCamera(moving, following, input.DeltaTime, ref result);

            result.CameraYawOffset = m_yawOffset;
            result.Pitch = m_pitch;
            result.Drag = m_drag;
            result.CursorLocked = m_drag != DragMode.kNone;
            result.CursorRestorePosition = m_dragStart;
            return result;
        }

        /*---------------------------------------------------------------------------------
        | --- UpdateButtons: Presses, clicks, drags starting, handing over and ending --- |
        ---------------------------------------------------------------------------------*/
        private void UpdateButtons(in Input input, ref Result result)
        {
            bool leftPressed = input.LeftButton && !m_leftWasHeld;
            bool rightPressed = input.RightButton && !m_rightWasHeld;
            bool leftReleased = !input.LeftButton && m_leftWasHeld;
            bool rightReleased = !input.RightButton && m_rightWasHeld;
            m_leftWasHeld = input.LeftButton;
            m_rightWasHeld = input.RightButton;

            if (leftPressed)
            {
                m_leftIgnored = !input.PressAllowed && m_drag == DragMode.kNone;
                if (!m_leftIgnored)
                    m_leftGesture.Press(input.Cursor);
            }
            if (rightPressed)
            {
                m_rightIgnored = !input.PressAllowed && m_drag == DragMode.kNone;
                if (!m_rightIgnored)
                    m_rightGesture.Press(input.Cursor);
            }

            bool leftActive = input.LeftButton && !m_leftIgnored;
            bool rightActive = input.RightButton && !m_rightIgnored;
            m_leftGesture.Move(input.Cursor, m_settings.DragThreshold);
            m_rightGesture.Move(input.Cursor, m_settings.DragThreshold);

            // Both buttons is a drag at once (and never a click); otherwise a button drags once past the threshold
            if (leftActive && rightActive)
            {
                m_leftGesture.ForceDrag();
                m_rightGesture.ForceDrag();
            }

            DragMode previous = m_drag;
            if (leftActive && rightActive)
                m_drag = DragMode.kBoth;
            else if (rightActive && m_rightGesture.IsDragging)
                m_drag = DragMode.kRight;
            else if (leftActive && m_leftGesture.IsDragging)
                m_drag = DragMode.kLeft;
            else
                m_drag = DragMode.kNone;

            if (previous == DragMode.kNone && m_drag != DragMode.kNone)
                m_dragStart = m_drag == DragMode.kRight ? m_rightGesture.PressPosition : m_leftGesture.PressPosition;

            if (leftReleased)
            {
                if (m_leftGesture.Release() && !m_leftIgnored)
                {
                    result.Clicked = true;
                    result.ClickPosition = m_leftGesture.PressPosition;
                }
                m_leftIgnored = false;
            }
            if (rightReleased)
            {
                m_rightGesture.Release();                   // a right click does nothing for now
                m_rightIgnored = false;
            }

            // Releasing a left drag with the camera away: Case B waits if moving, Case A otherwise
            if (previous == DragMode.kLeft && m_drag == DragMode.kNone)
                m_camera = Mathf.Abs(m_yawOffset) <= kAligned ? CameraState.kBehind : CameraState.kWaiting;
        }

        /*------------------------------------------------------------------------------------------------
        | --- UpdateCamera: Case A alignment, Case B wait and swing, and following keeping it behind --- |
        ------------------------------------------------------------------------------------------------*/
        private void UpdateCamera(bool moving, bool following, float deltaTime, ref Result result)
        {
            // Moving (Case A, or following with the right button): the character turns to the camera's direction
            if (m_camera == CameraState.kAway && moving)
                m_camera = CameraState.kAligning;
            if (m_camera == CameraState.kWaiting && following)
                m_camera = CameraState.kAligning;

            switch (m_camera)
            {
                case CameraState.kAligning:
                    float step = m_settings.AlignTurnSpeed <= 0f
                        ? m_yawOffset
                        : Mathf.Clamp(m_yawOffset, -m_settings.AlignTurnSpeed * deltaTime, m_settings.AlignTurnSpeed * deltaTime);
                    result.CharacterTurn += step;
                    m_yawOffset -= step;
                    result.MoveBasisOffset = m_yawOffset;   // move where the camera looks from the first frame
                    if (Mathf.Abs(m_yawOffset) <= kAligned)
                        SetBehind();
                    break;

                case CameraState.kWaiting:
                    if (!moving)
                    {
                        m_camera = CameraState.kAway;       // stopped before the wait ended: the swing is cancelled
                        break;
                    }
                    m_waited += deltaTime;
                    if (m_waited >= m_settings.SwingWait)
                        m_camera = CameraState.kSwinging;
                    break;

                case CameraState.kSwinging:
                    m_yawOffset = Mathf.MoveTowards(m_yawOffset, 0f, m_settings.SwingSpeed * deltaTime);
                    if (Mathf.Abs(m_yawOffset) <= kAligned)
                        SetBehind();
                    break;
            }

            if (m_camera != CameraState.kWaiting)
                m_waited = 0f;
        }

        /*--------------------------------------------------------
        | --- SetBehind: The camera is directly behind again --- |
        --------------------------------------------------------*/
        private void SetBehind()
        {
            m_yawOffset = 0f;
            m_camera = CameraState.kBehind;
        }

        /*------------------------------------------------------------------------------------------------
        | --- Cancel: Ends any drag and forgets held keys (input locked); the camera keeps its angle --- |
        ------------------------------------------------------------------------------------------------*/
        public void Cancel()
        {
            m_leftGesture.Cancel();
            m_rightGesture.Cancel();
            m_forwardBack.Reset();
            m_leftRight.Reset();
            m_leftWasHeld = m_rightWasHeld = false;
            m_leftIgnored = m_rightIgnored = false;
            m_drag = DragMode.kNone;
            if (m_camera != CameraState.kBehind)
                m_camera = CameraState.kAway;
        }
    }
}