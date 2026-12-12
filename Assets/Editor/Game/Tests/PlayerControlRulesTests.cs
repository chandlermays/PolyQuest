/*---------------------------
| File: PlayerControlRulesTests.cs
| Author: Chandler Mays
----------------------------*/
using NUnit.Framework;
using UnityEngine;
//---------------------------------
using PolyQuest.Player;

namespace PolyQuest.Tests
{
    // The slice's control rules, frame by frame, without a scene or simulated devices. A small driver keeps the
    // character's yaw (summing every turn the rules ask for), so the camera's world direction can be checked too.
    public class PlayerControlRulesTests
    {
        private const float kDeltaTime = 0.1f;
        private const float kTurnSpeed = 180f;          // degrees per second
        private const float kAlignSpeed = 720f;
        private const float kSwingWait = 1f;
        private const float kSwingSpeed = 360f;
        private const float kTolerance = 0.01f;
        private static readonly Vector2 kCursor = new Vector2(400f, 300f);

        private PlayerControlRules m_rules;
        private PlayerControlRules.Result m_last;
        private float m_characterYaw;

        // What's held this frame; each test sets these, then calls Step
        private bool m_w, m_s, m_a, m_d, m_leftButton, m_rightButton, m_overUI;
        private float m_turn;
        private Vector2 m_cursor;
        private Vector2 m_look;

        private float CameraWorldYaw => m_characterYaw + m_last.CameraYawOffset;

        /*------------------------------------------------------------------
        | --- SetUp: Fresh rules with 1 degree per pixel, nothing held --- |
        ------------------------------------------------------------------*/
        [SetUp]
        public void SetUp()
        {
            m_rules = new PlayerControlRules(Settings(kAlignSpeed), 15f);
            m_characterYaw = 0f;
            m_w = m_s = m_a = m_d = m_leftButton = m_rightButton = m_overUI = false;
            m_turn = 0f;
            m_cursor = kCursor;
            m_look = Vector2.zero;
            m_last = default;
        }


        /*-----------------
        | --- Helpers --- |
        -----------------*/
        /*------------------------------------------------------------------------
        | --- Settings: The rules' tunables, with a chosen Case A turn speed --- |
        ------------------------------------------------------------------------*/
        private static PlayerControlRules.Settings Settings(float alignSpeed) => new PlayerControlRules.Settings
        {
            DragThreshold = 6f,
            LookSensitivity = 1f,
            PitchMin = -10f,
            PitchMax = 45f,
            TurnSpeed = kTurnSpeed,
            AlignTurnSpeed = alignSpeed,
            SwingWait = kSwingWait,
            SwingSpeed = kSwingSpeed,
        };

        /*------------------------------------------------------------------------------------
        | --- Step: One frame with what's held now; the character turns as the rules ask --- |
        ------------------------------------------------------------------------------------*/
        private PlayerControlRules.Result Step(int frames = 1)
        {
            for (int i = 0; i < frames; ++i)
            {
                m_last = m_rules.Tick(new PlayerControlRules.Input
                {
                    Forward = m_w,
                    Backward = m_s,
                    Left = m_a,
                    Right = m_d,
                    Turn = m_turn,
                    LeftButton = m_leftButton,
                    RightButton = m_rightButton,
                    PressAllowed = !m_overUI,
                    Cursor = m_cursor,
                    LookDelta = m_look,
                    DeltaTime = kDeltaTime,
                });
                m_characterYaw += m_last.CharacterTurn;
                m_look = Vector2.zero;                  // mouse movement lasts one frame
            }
            return m_last;
        }

        /*------------------------------------------------------------------------------------------------
        | --- DragRight: Moves the cursor (and the mouse delta) right by some pixels, over one frame --- |
        ------------------------------------------------------------------------------------------------*/
        private PlayerControlRules.Result DragRight(float pixels)
        {
            m_cursor += new Vector2(pixels, 0f);
            m_look = new Vector2(pixels, 0f);
            return Step();
        }

        /*---------------------------------------------------------------------------
        | --- OrbitLeftDrag: A whole left drag that orbits the camera, released --- |
        ---------------------------------------------------------------------------*/
        private void OrbitLeftDrag(float pixels)
        {
            m_leftButton = true;
            Step();
            DragRight(pixels);
            m_leftButton = false;
            Step();
        }


        /*-------------------------------
        | --- Clicking and Dragging --- |
        -------------------------------*/
        /*-----------------------------------------------------------------------------------------------------
        | --- LeftPress_ReleasedWithinTheThreshold_IsAClick: A short left press is a click; nothing turns --- |
        -----------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("A left press released within the pixel threshold is a click: it's reported, and nothing turns or locks.")]
        public void LeftPress_ReleasedWithinTheThreshold_IsAClick()
        {
            m_leftButton = true;
            Step();
            m_cursor += new Vector2(5f, 0f);
            Step();
            m_leftButton = false;
            PlayerControlRules.Result result = Step();

            Assert.That(result.Clicked, Is.True);
            Assert.That(result.ClickPosition, Is.EqualTo(kCursor));
            Assert.That(result.CursorLocked, Is.False);
            Assert.That(m_characterYaw, Is.EqualTo(0f));
            Assert.That(result.CameraYawOffset, Is.EqualTo(0f));
        }

        /*--------------------------------------------------------------------------------------------
        | --- LeftDrag_OrbitsOnlyTheCamera: Left drag turns the camera only and locks the cursor --- |
        --------------------------------------------------------------------------------------------*/
        [Test]
        [Description("A left drag orbits only the camera: the character keeps its facing, the cursor locks while dragging, and releasing is not a click.")]
        public void LeftDrag_OrbitsOnlyTheCamera()
        {
            m_leftButton = true;
            Step();
            PlayerControlRules.Result dragging = DragRight(30f);
            m_leftButton = false;
            PlayerControlRules.Result released = Step();

            Assert.That(dragging.CursorLocked, Is.True);
            Assert.That(dragging.CameraYawOffset, Is.EqualTo(30f).Within(kTolerance));
            Assert.That(m_characterYaw, Is.EqualTo(0f));
            Assert.That(released.Clicked, Is.False);
            Assert.That(released.CursorLocked, Is.False);
            Assert.That(released.CursorRestorePosition, Is.EqualTo(kCursor), "the cursor goes back where the drag started");
        }

        /*------------------------------------------------------------------------------------------------------------------------
        | --- LeftDrag_QE_TurnTheCharacter_TheCameraStaysStill: During a left drag, Q/E turn the character; the camera holds --- |
        ------------------------------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("During a left drag, Q/E turn the character in place while the camera stays still in the world.")]
        public void LeftDrag_QE_TurnTheCharacter_TheCameraStaysStill()
        {
            m_leftButton = true;
            Step();
            DragRight(30f);
            float cameraBefore = CameraWorldYaw;

            m_turn = 1f;
            Step(2);

            Assert.That(m_characterYaw, Is.EqualTo(kTurnSpeed * kDeltaTime * 2f).Within(kTolerance), "E turned the character");
            Assert.That(CameraWorldYaw, Is.EqualTo(cameraBefore).Within(kTolerance), "the camera didn't move");
        }

        /*--------------------------------------------------------------------------------------------------------
        | --- LeftDrag_W_MovesAlongTheCharactersFacing: During a left drag, W follows the character's facing --- |
        --------------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("During a left drag, W moves along the character's own facing, whatever the camera's direction.")]
        public void LeftDrag_W_MovesAlongTheCharactersFacing()
        {
            m_leftButton = true;
            Step();
            DragRight(60f);

            m_w = true;
            PlayerControlRules.Result result = Step();

            Assert.That(result.Move, Is.EqualTo(new Vector2(0f, 1f)));
            Assert.That(result.MoveBasisOffset, Is.EqualTo(0f));
            Assert.That(m_characterYaw, Is.EqualTo(0f));
        }

        /*-----------------------------------------------------------------------------------------------------
        | --- RightDrag_Standing_OrbitsTheCameraOnly: Standing still, a right drag orbits the camera only --- |
        -----------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("A right drag while standing still orbits only the camera (yaw and pitch); the character keeps its facing.")]
        public void RightDrag_Standing_OrbitsTheCameraOnly()
        {
            m_rightButton = true;
            Step();
            PlayerControlRules.Result result = DragRight(30f);

            Assert.That(result.CursorLocked, Is.True);
            Assert.That(result.CameraYawOffset, Is.EqualTo(30f).Within(kTolerance), "the camera orbits");
            Assert.That(m_characterYaw, Is.EqualTo(0f), "the character keeps its facing");
        }

        /*-------------------------------------------------------------------------------------------------------------
        | --- RightDrag_StartingToMove_LinesUp_ThenSteers: Moving with right held lines up, then the mouse steers --- |
        -------------------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("Starting to move with the right button held lines the character up with the camera (moving the camera's way from the first frame); while it keeps moving, the mouse turns both together.")]
        public void RightDrag_StartingToMove_LinesUp_ThenSteers()
        {
            m_rightButton = true;
            Step();
            DragRight(60f);
            float camera = CameraWorldYaw;

            m_w = true;
            PlayerControlRules.Result first = Step();
            float firstMoveDirection = m_characterYaw + first.MoveBasisOffset;
            PlayerControlRules.Result steering = DragRight(20f);

            Assert.That(firstMoveDirection, Is.EqualTo(camera).Within(kTolerance), "moves the camera's way from the first frame");
            Assert.That(m_characterYaw, Is.EqualTo(camera + 20f).Within(kTolerance), "lined up, then turned with the mouse");
            Assert.That(steering.CameraYawOffset, Is.EqualTo(0f).Within(kTolerance), "the camera stays behind");
        }

        /*--------------------------------------------------------------------------------------------------------------
        | --- RightDrag_StoppingWithRightHeld_OrbitsOnlyAgain: Stopping with right held goes back to orbiting only --- |
        --------------------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("Stopping with the right button still held goes back to orbiting the camera only; moving again lines the character up again.")]
        public void RightDrag_StoppingWithRightHeld_OrbitsOnlyAgain()
        {
            m_rightButton = true;
            m_w = true;
            Step();
            DragRight(20f);
            float yawWhileMoving = m_characterYaw;

            m_w = false;
            PlayerControlRules.Result orbiting = DragRight(30f);
            float yawAfterOrbit = m_characterYaw;
            m_w = true;
            Step();

            Assert.That(yawAfterOrbit, Is.EqualTo(yawWhileMoving).Within(kTolerance), "standing, the mouse didn't turn the character");
            Assert.That(orbiting.CameraYawOffset, Is.EqualTo(30f).Within(kTolerance), "it orbited the camera");
            Assert.That(m_characterYaw, Is.EqualTo(yawWhileMoving + 30f).Within(kTolerance), "moving again lined it up");
        }

        /*--------------------------------------------------------------------------------------------------------------------
        | --- RightDrag_ReleasedStanding_TheNextMoveIsCaseA: Released standing with the camera away: next move is Case A --- |
        --------------------------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("Releasing a right drag while standing with the camera away is the same as after a left drag: the next movement is Case A.")]
        public void RightDrag_ReleasedStanding_TheNextMoveIsCaseA()
        {
            m_rightButton = true;
            Step();
            DragRight(80f);
            m_rightButton = false;
            Step(15);
            float camera = CameraWorldYaw;
            float stayed = m_last.CameraYawOffset;

            m_w = true;
            Step(2);

            Assert.That(stayed, Is.EqualTo(80f).Within(kTolerance), "the camera stayed away after the release");
            Assert.That(m_characterYaw, Is.EqualTo(camera).Within(kTolerance), "moving turned the character to the camera");
            Assert.That(m_last.CameraYawOffset, Is.EqualTo(0f).Within(kTolerance));
        }

        /*-----------------------------------------------------------------------------------------------------
        | --- RightDrag_QE_StrafeLikeAD_AndCountAsMoving: With right held, Q/E strafe and count as moving --- |
        -----------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("With the right button held, Q/E strafe exactly like A/D instead of turning, and strafing counts as moving: the character lines up with the camera.")]
        public void RightDrag_QE_StrafeLikeAD_AndCountAsMoving()
        {
            m_rightButton = true;
            Step();
            DragRight(10f);
            float camera = CameraWorldYaw;

            m_turn = -1f;
            PlayerControlRules.Result result = Step();

            Assert.That(result.Move, Is.EqualTo(new Vector2(-1f, 0f)), "Q strafes left");
            Assert.That(m_characterYaw, Is.EqualTo(camera).Within(kTolerance), "lined up with the camera, not turned by Q");
        }

        /*--------------------------------------------------------------------------
        | --- RightClick_DoesNothing: A short right press does nothing for now --- |
        --------------------------------------------------------------------------*/
        [Test]
        [Description("A right press released within the threshold does nothing for now: no click is reported.")]
        public void RightClick_DoesNothing()
        {
            m_rightButton = true;
            Step();
            m_rightButton = false;
            PlayerControlRules.Result result = Step();

            Assert.That(result.Clicked, Is.False);
            Assert.That(result.CursorLocked, Is.False);
            Assert.That(m_characterYaw, Is.EqualTo(0f));
        }

        /*---------------------------------------------------------------------------------------
        | --- APressOverUI_StartsNoDragOrClick: A press over UI starts no drag and no click --- |
        ---------------------------------------------------------------------------------------*/
        [Test]
        [Description("A press that starts over UI starts no drag and reports no click, even if the mouse moves far.")]
        public void APressOverUI_StartsNoDragOrClick()
        {
            m_overUI = true;
            m_leftButton = true;
            Step();
            m_overUI = false;
            PlayerControlRules.Result dragging = DragRight(50f);
            m_leftButton = false;
            PlayerControlRules.Result released = Step();

            Assert.That(dragging.CursorLocked, Is.False);
            Assert.That(dragging.CameraYawOffset, Is.EqualTo(0f));
            Assert.That(released.Clicked, Is.False);
        }


        /*----------------------
        | --- Both Buttons --- |
        ----------------------*/
        /*----------------------------------------------------------------------------
        | --- BothButtons_RunForwardAndSteer: Both buttons run forward and steer --- |
        ----------------------------------------------------------------------------*/
        [Test]
        [Description("Both buttons run forward (as if W were held) and steer like a right drag.")]
        public void BothButtons_RunForwardAndSteer()
        {
            m_leftButton = m_rightButton = true;
            Step();
            PlayerControlRules.Result result = DragRight(20f);

            Assert.That(result.Move, Is.EqualTo(new Vector2(0f, 1f)));
            Assert.That(m_characterYaw, Is.EqualTo(20f).Within(kTolerance));
            Assert.That(result.CursorLocked, Is.True);
        }

        /*-------------------------------------------------------------------------------------------------
        | --- BothButtons_BehaveLikeW_WithSAndA: Both buttons act as W: S backs up, A adds a diagonal --- |
        -------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("Both buttons behave like W: pressing S backs up, releasing S resumes the run, and A adds a forward diagonal.")]
        public void BothButtons_BehaveLikeW_WithSAndA()
        {
            m_leftButton = m_rightButton = true;
            Step();

            m_s = true;
            PlayerControlRules.Result backing = Step();
            m_s = false;
            PlayerControlRules.Result resumed = Step();
            m_a = true;
            PlayerControlRules.Result diagonal = Step();

            Assert.That(backing.Move.y, Is.EqualTo(-1f), "S backs up");
            Assert.That(resumed.Move.y, Is.EqualTo(1f), "the run resumes");
            Assert.That(diagonal.Move, Is.EqualTo(new Vector2(-1f, 1f)), "forward-left");
        }

        /*--------------------------------------------------------------------------------------------------------------
        | --- BothButtons_ReleasingLeft_HandsOverToARightDrag: Releasing left from both hands over to a right drag --- |
        --------------------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("From both buttons, releasing left hands over to a right drag at once: the run stops, so standing, the mouse orbits only; no click.")]
        public void BothButtons_ReleasingLeft_HandsOverToARightDrag()
        {
            m_leftButton = m_rightButton = true;
            Step();

            m_leftButton = false;
            Step();
            PlayerControlRules.Result result = DragRight(15f);

            Assert.That(result.Drag, Is.EqualTo(PlayerControlRules.DragMode.kRight));
            Assert.That(result.Move, Is.EqualTo(Vector2.zero), "forward running stops");
            Assert.That(result.CameraYawOffset, Is.EqualTo(15f).Within(kTolerance), "standing: the camera orbits");
            Assert.That(m_characterYaw, Is.EqualTo(0f).Within(kTolerance));
            Assert.That(result.CursorLocked, Is.True);
            Assert.That(result.Clicked, Is.False);
        }

        /*--------------------------------------------------------------------------------------------------------------
        | --- BothButtons_ReleasingRight_HandsOverToALeftDrag: Releasing right from both hands over to a left drag --- |
        --------------------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("From both buttons, releasing right hands over to a left drag at once: the run stops and only the camera orbits.")]
        public void BothButtons_ReleasingRight_HandsOverToALeftDrag()
        {
            m_leftButton = m_rightButton = true;
            Step();

            m_rightButton = false;
            Step();
            PlayerControlRules.Result result = DragRight(15f);

            Assert.That(result.Drag, Is.EqualTo(PlayerControlRules.DragMode.kLeft));
            Assert.That(result.Move, Is.EqualTo(Vector2.zero));
            Assert.That(m_characterYaw, Is.EqualTo(0f).Within(kTolerance), "the character keeps its facing");
            Assert.That(result.CameraYawOffset, Is.EqualTo(15f).Within(kTolerance), "the camera orbits");
        }


        /*---------------------------
        | --- After a Left Drag --- |
        ---------------------------*/
        /*----------------------------------------------------------------------------------------------------------------------
        | --- CaseA_ReleaseThenMove_TheCharacterTurnsToTheCamera: Released, then moving: the character turns to the camera --- |
        ----------------------------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("Case A: released first, then moving: the character turns to the camera's direction while the camera stays still, and moves that way from the first frame.")]
        public void CaseA_ReleaseThenMove_TheCharacterTurnsToTheCamera()
        {
            OrbitLeftDrag(90f);
            float camera = CameraWorldYaw;

            m_w = true;
            PlayerControlRules.Result first = Step();
            float firstMoveDirection = m_characterYaw + first.MoveBasisOffset;
            Step(2);

            Assert.That(firstMoveDirection, Is.EqualTo(camera).Within(kTolerance), "moves where the camera looks from the first frame");
            Assert.That(m_characterYaw, Is.EqualTo(camera).Within(kTolerance), "the character now faces it");
            Assert.That(CameraWorldYaw, Is.EqualTo(camera).Within(kTolerance), "the camera stayed where it was");
            Assert.That(m_last.CameraYawOffset, Is.EqualTo(0f).Within(kTolerance), "and is behind the character again");
        }

        /*---------------------------------------------------------------------------
        | --- CaseA_TurnSpeedZero_Snaps: A Case A turn speed of 0 snaps at once --- |
        ---------------------------------------------------------------------------*/
        [Test]
        [Description("Case A with a turn speed of 0: the character snaps to the camera's direction on the first frame.")]
        public void CaseA_TurnSpeedZero_Snaps()
        {
            m_rules = new PlayerControlRules(Settings(alignSpeed: 0f), 15f);
            OrbitLeftDrag(120f);

            m_d = true;
            Step();

            Assert.That(m_characterYaw, Is.EqualTo(120f).Within(kTolerance));
        }

        /*--------------------------------------------------------------------------------------------------------------------
        | --- CaseB_MovingAtRelease_TheCameraWaits_ThenSwingsBack: Moving at release: the camera waits, then swings back --- |
        --------------------------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("Case B: already moving when the drag is released, the character keeps its direction; the camera waits, then swings back behind.")]
        public void CaseB_MovingAtRelease_TheCameraWaits_ThenSwingsBack()
        {
            m_w = true;
            m_leftButton = true;
            Step();
            DragRight(90f);
            m_leftButton = false;
            Step();

            Step(Mathf.RoundToInt(kSwingWait / kDeltaTime) - 2);
            float duringWait = m_last.CameraYawOffset;
            Step(10);

            Assert.That(m_characterYaw, Is.EqualTo(0f), "the character kept its direction");
            Assert.That(duringWait, Is.EqualTo(90f).Within(kTolerance), "the camera waited");
            Assert.That(m_last.CameraYawOffset, Is.EqualTo(0f).Within(kTolerance), "then swung back behind");
        }

        /*-------------------------------------------------------------------------------------------------
        | --- CaseB_StoppingDuringTheWait_CancelsTheSwing: Stopping during the wait cancels the swing --- |
        -------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("Case B: stopping before the wait ends cancels the swing; the camera stays, and the next movement follows Case A.")]
        public void CaseB_StoppingDuringTheWait_CancelsTheSwing()
        {
            m_w = true;
            m_leftButton = true;
            Step();
            DragRight(90f);
            m_leftButton = false;
            Step(3);

            m_w = false;
            Step(20);
            float stayed = m_last.CameraYawOffset;
            float camera = CameraWorldYaw;
            m_a = true;
            Step(3);

            Assert.That(stayed, Is.EqualTo(90f).Within(kTolerance), "the swing was cancelled");
            Assert.That(m_characterYaw, Is.EqualTo(camera).Within(kTolerance), "moving again turned the character to the camera");
        }

        /*----------------------------------------------------------------------------------------------
        | --- CaseB_StoppingDuringTheSwing_FinishesIt: Stopping mid-swing still finishes the swing --- |
        ----------------------------------------------------------------------------------------------*/
        [Test]
        [Description("Case B: stopping after the swing has started doesn't stop it; the camera finishes swinging back behind.")]
        public void CaseB_StoppingDuringTheSwing_FinishesIt()
        {
            m_w = true;
            m_leftButton = true;
            Step();
            DragRight(170f);
            m_leftButton = false;
            Step(Mathf.RoundToInt(kSwingWait / kDeltaTime) + 2);
            float swinging = m_last.CameraYawOffset;

            m_w = false;
            Step(10);

            Assert.That(swinging, Is.GreaterThan(0f).And.LessThan(170f), "the swing had started");
            Assert.That(m_last.CameraYawOffset, Is.EqualTo(0f).Within(kTolerance), "and finished");
            Assert.That(m_characterYaw, Is.EqualTo(0f), "the character didn't turn");
        }

        /*-----------------------------------------------------------------------------------------------------
        | --- QE_AfterARelease_SwingTheCameraBackBehind: Q/E after a release swing the camera back behind --- |
        -----------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("Q/E after a left drag: the character turns, and the camera swings back behind it.")]
        public void QE_AfterARelease_SwingTheCameraBackBehind()
        {
            OrbitLeftDrag(90f);

            m_turn = -1f;
            Step();
            m_turn = 0f;
            Step(10);

            Assert.That(m_characterYaw, Is.LessThan(0f), "Q turned the character");
            Assert.That(m_last.CameraYawOffset, Is.EqualTo(0f).Within(kTolerance), "the camera is behind it again");
        }

        /*--------------------------------------------------------------------------------------------------------------
        | --- RightDrag_AfterAnOrbit_LinesUpOnlyOnceMoving: After an orbit, a right drag lines up only once moving --- |
        --------------------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("A right drag after a left drag doesn't turn the character while it stands still; it lines up with the camera once it moves.")]
        public void RightDrag_AfterAnOrbit_LinesUpOnlyOnceMoving()
        {
            OrbitLeftDrag(60f);
            float camera = CameraWorldYaw;

            m_rightButton = true;
            Step();
            m_cursor += new Vector2(10f, 0f);       // past the threshold, without turning further
            Step(2);
            float standing = m_characterYaw;
            m_w = true;
            Step();

            Assert.That(standing, Is.EqualTo(0f), "standing: no turn");
            Assert.That(m_characterYaw, Is.EqualTo(camera).Within(kTolerance), "moving: lined up");
            Assert.That(m_last.CameraYawOffset, Is.EqualTo(0f).Within(kTolerance));
        }

        /*----------------------------------------------------------------------------------------------------
        | --- AnOrbitPastHalfATurn_TurnsBackTheShortWay: Past half a turn, lining up takes the short way --- |
        ----------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("An orbit past half a turn turns back the short way: the camera's angle from behind wraps, so lining up turns 10 degrees, not 350.")]
        public void AnOrbitPastHalfATurn_TurnsBackTheShortWay()
        {
            OrbitLeftDrag(350f);

            m_w = true;
            Step();

            Assert.That(m_characterYaw, Is.EqualTo(-10f).Within(kTolerance));
        }

        /*-------------------------------------------------------------------------------------------------------------------------------------------
        | --- SpinningDuringALeftDrag_StaysWithinHalfATurn: Spinning with E while orbiting never wraps past +/-180; Q swings back the short way --- |
        -------------------------------------------------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("Left drag, E held for three full turns, release, then Q: the camera's angle from behind never goes past +/-180 degrees, and it returns behind the short way.")]
        public void SpinningDuringALeftDrag_StaysWithinHalfATurn()
        {
            m_leftButton = true;
            Step();
            DragRight(170f);

            float largest = 0f;
            m_turn = 1f;
            int fullTurns = Mathf.RoundToInt(3f * 360f / (kTurnSpeed * kDeltaTime));
            for (int i = 0; i < fullTurns; ++i)
                largest = Mathf.Max(largest, Mathf.Abs(Step().CameraYawOffset));
            m_turn = 0f;
            m_leftButton = false;
            Step();

            m_turn = -1f;
            float previous = Mathf.Abs(Step().CameraYawOffset);
            m_turn = 0f;
            bool alwaysCloser = true;
            for (int i = 0; i < 20; ++i)
            {
                float now = Mathf.Abs(Step().CameraYawOffset);
                largest = Mathf.Max(largest, now);
                alwaysCloser &= now <= previous + kTolerance;
                previous = now;
            }

            Assert.That(largest, Is.LessThanOrEqualTo(180f + kTolerance), "never past half a turn");
            Assert.That(alwaysCloser, Is.True, "the swing only ever closed in: the short way");
            Assert.That(m_last.CameraYawOffset, Is.EqualTo(0f).Within(kTolerance), "behind the character again");
        }

        /*---------------------------------------------------------------------------------------------------------------------
        | --- CaseB_From190Degrees_SwingsBackTheShortWay: An orbit to 190 wraps to -170 and swings back without passing 0 --- |
        ---------------------------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("Case B from a 190 degree orbit: the angle from behind wraps to -170 and swings back to 0, never going above 0 on the way.")]
        public void CaseB_From190Degrees_SwingsBackTheShortWay()
        {
            m_w = true;
            m_leftButton = true;
            Step();
            float released = DragRight(190f).CameraYawOffset;
            m_leftButton = false;

            float highest = float.MinValue;
            for (int i = 0; i < 30; ++i)
                highest = Mathf.Max(highest, Step().CameraYawOffset);

            Assert.That(released, Is.EqualTo(-170f).Within(kTolerance), "wrapped to the short side");
            Assert.That(highest, Is.LessThanOrEqualTo(kTolerance), "never above 0 along the way");
            Assert.That(m_last.CameraYawOffset, Is.EqualTo(0f).Within(kTolerance), "finished behind");
        }

        /*---------------------------------------------------------------------------------------------------------------------------------------
        | --- LeftHeld_ThenRightAdded_LinesUpAtTheCaseASpeed: With the camera away, adding right lines the character up at the Case A speed --- |
        ---------------------------------------------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("Left held with the camera away, then right added: both buttons run forward, so the character turns to the camera at the Case A turn speed and runs the camera's way from the first frame.")]
        public void LeftHeld_ThenRightAdded_LinesUpAtTheCaseASpeed()
        {
            m_leftButton = true;
            Step();
            DragRight(150f);
            float camera = CameraWorldYaw;

            m_rightButton = true;
            PlayerControlRules.Result first = Step();
            float firstTurn = m_characterYaw;
            float firstMoveDirection = m_characterYaw + first.MoveBasisOffset;
            Step(2);

            Assert.That(first.Move, Is.EqualTo(new Vector2(0f, 1f)), "running forward");
            Assert.That(firstTurn, Is.EqualTo(kAlignSpeed * kDeltaTime).Within(kTolerance), "turned at the Case A speed");
            Assert.That(firstMoveDirection, Is.EqualTo(camera).Within(kTolerance), "ran the camera's way from the first frame");
            Assert.That(m_characterYaw, Is.EqualTo(camera).Within(kTolerance), "then lined up");
        }


        /*--------------------------------
        | --- Pitch and Locked Input --- |
        --------------------------------*/
        /*---------------------------------------------------------------------------------------------
        | --- Pitch_StaysWhereDragged_WithinItsRange: Pitch stays where dragged, within its range --- |
        ---------------------------------------------------------------------------------------------*/
        [Test]
        [Description("Pitch stays where it was dragged, within its range, and swinging back is horizontal only.")]
        public void Pitch_StaysWhereDragged_WithinItsRange()
        {
            m_w = true;
            m_leftButton = true;
            Step();
            m_cursor += new Vector2(20f, 0f);
            m_look = new Vector2(20f, -15f);                // mouse down: the camera tilts up and over
            Step();
            m_look = new Vector2(0f, -500f);
            Step();
            m_leftButton = false;
            Step(20);                                       // Case B swings the camera back

            Assert.That(m_last.Pitch, Is.EqualTo(45f).Within(kTolerance), "clamped to the top of its range, and kept");
            Assert.That(m_last.CameraYawOffset, Is.EqualTo(0f).Within(kTolerance));
        }

        /*-------------------------------------------------------------------------------------------------
        | --- Cancel_EndsTheDrag_AndUnlocksTheCursor: Locked input ends the drag and frees the cursor --- |
        -------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("Cancelling (input locked) ends a drag and unlocks the cursor; the camera keeps its angle and no click is reported.")]
        public void Cancel_EndsTheDrag_AndUnlocksTheCursor()
        {
            m_leftButton = true;
            Step();
            DragRight(40f);

            m_rules.Cancel();
            m_leftButton = false;
            PlayerControlRules.Result result = Step();

            Assert.That(result.CursorLocked, Is.False);
            Assert.That(result.Clicked, Is.False);
            Assert.That(result.CameraYawOffset, Is.EqualTo(40f).Within(kTolerance));
        }
    }
}