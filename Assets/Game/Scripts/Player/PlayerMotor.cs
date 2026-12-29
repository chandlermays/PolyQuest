/*---------------------------
| File: PlayerMotor.cs
| Author: Chandler Mays
----------------------------*/
using Newtonsoft.Json.Linq;
using UnityEngine;
//---------------------------------
using PolyQuest.Components;
using PolyQuest.Saving;

namespace PolyQuest.Player
{
    /* ---------------------------------------------------------------------------------------------
     * Role: Moves the Player with a CharacterController, as commanded by PlayerControls.          *
     *                                                                                             *
     * Responsibilities:                                                                           *
     *      - Runs at three speeds by direction: forward (W and W diagonals), strafe (A/D alone)   *
     *        and backpedal (S and S diagonals); walking is one speed in every direction.          *
     *      - Turns only when told to (Q/E, steering, or turning to the camera).                   *
     *      - Moves relative to its facing, or to a basis offset from it (turning to the camera).  *
     *      - Keeps the character on the ground with gravity; does nothing once dead.              *
     *      - Jumps on request, with a jump buffer (a press just before landing) and coyote time   *
     *        (a press just after leaving an edge); moves in the air exactly as on the ground.     *
     *      - Reports being airborne, and falling once airborne longer than the fall delay.        *
     *      - Feeds the Animator: Speed, IsWalking, MoveX/MoveY (direction) and LocomotionSpeed    *
     *        (clip playback matched to movement speed in all eight directions, so feet don't      *
     *        slide).                                                                              *
     *      - Feeds the Animator the turn as well: Turn (-1 left, +1 right, 0 none) from the       *
     *        actual turn, and TurnPlaybackSpeed matching the turn clip to the turn rate.          *
     *      - Teleports safely and saves its position and facing.                                  *
     * ------------------------------------------------------------------------------------------- */
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour, ISaveable
    {
        [Header("Speeds (metres per second)")]
        [Tooltip("Running forward: W, and diagonals with W.")]
        [SerializeField] private float m_forwardSpeed = 5.31f;
        [Tooltip("Strafing: A or D alone.")]
        [SerializeField] private float m_strafeSpeed = 3.25f;
        [Tooltip("Backpedalling: S, and diagonals with S.")]
        [SerializeField] private float m_backpedalSpeed = 1.898f;
        [Tooltip("Walking (the SetWalking toggle): one speed in every direction.")]
        [SerializeField] private float m_walkSpeed = 1.446f;
        [Tooltip("Q/E turn speed, in degrees per second.")]
        [SerializeField] private float m_turnSpeed = 180f;

        [Header("Clip Speeds (metres per second each clip is authored at)")]
        [Tooltip("Run tree: the forward clip and the forward diagonal clips.")]
        [SerializeField] private float m_runClipSpeed = 3.795f;
        [Tooltip("Run tree: the left and right strafe clips.")]
        [SerializeField] private float m_strafeRunClipSpeed = 3.795f;
        [Tooltip("Run tree: the walking-backwards clips (back and back diagonals).")]
        [SerializeField] private float m_backpedalClipSpeed = 1.898f;
        [Tooltip("Walk tree: every clip.")]
        [SerializeField] private float m_walkClipSpeed = 1.898f;
        [Tooltip("The in-place turn clips' authored turn rate, in degrees per second.")]
        [SerializeField] private float m_turnClipRate = 90f;

        [Header("Jumping and Falling")]
        [Tooltip("How high a jump rises, in metres.")]
        [SerializeField] private float m_jumpHeight = 1.2f;
        [Tooltip("Seconds a jump press is remembered before landing. 0 = off.")]
        [SerializeField] private float m_jumpBuffer = 0.1f;
        [Tooltip("Seconds after leaving an edge during which a jump still works. 0 = off.")]
        [SerializeField] private float m_coyoteTime = 0.1f;
        [Tooltip("Seconds airborne before the Player counts as falling (and the Fall clip plays), so curbs and steps don't trigger it.")]
        [SerializeField] private float m_fallDelay = 0.2f;
        [SerializeField] private float m_gravity = -20f;

        private const float kGroundedStick = -2f;       // keeps the controller pressed onto slopes and steps
        private const float kMinClipSpeed = 0.01f;
        private const int kDirections = 8;              // the blend trees have a clip every 45 degrees

        private static readonly int kSpeed = Animator.StringToHash("Speed");
        private static readonly int kMoveX = Animator.StringToHash("MoveX");
        private static readonly int kMoveY = Animator.StringToHash("MoveY");
        private static readonly int kIsWalking = Animator.StringToHash("IsWalking");
        private static readonly int kLocomotionSpeed = Animator.StringToHash("LocomotionSpeed");
        private static readonly int kTurn = Animator.StringToHash("Turn");
        private static readonly int kTurnPlaybackSpeed = Animator.StringToHash("TurnPlaybackSpeed");
        private static readonly int kJump = Animator.StringToHash("Jump");
        private static readonly int kIsGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int kIsFalling = Animator.StringToHash("IsFalling");

        private CharacterController m_controller;
        private Animator m_animator;
        private HealthComponent m_health;

        private Vector3 m_planarVelocity;
        private Vector2 m_moveDirection;                // the held direction in the character's frame (x right, y forward)
        private float m_verticalSpeed;
        private bool m_isWalking;
        private float m_locomotionSpeed = 1f;
        private float m_turnDirection;                  // -1 turned left this frame, +1 right, 0 not turning
        private float m_turnPlaybackSpeed = 1f;

        private bool m_isGrounded;
        private bool m_jumpedThisFrame;
        private float m_timeSinceJumpPressed = float.PositiveInfinity;
        private float m_timeSinceGrounded = float.PositiveInfinity;
        private float m_timeAirborne;

        private Vector2 m_commandMove;
        private float m_commandTurn;
        private float m_commandBasisOffset;

        public float Facing => transform.eulerAngles.y;
        public bool IsWalking => m_isWalking;
        public bool IsGrounded => m_isGrounded;
        public bool IsAirborne => !m_isGrounded;                // off the ground: no attacks, casts or dodges
        public bool IsFalling => !m_isGrounded && m_timeAirborne >= m_fallDelay;
        public Vector3 PlanarVelocity => m_planarVelocity;
        public float LocomotionSpeed => m_locomotionSpeed;     // clip playback rate for the current movement
        public float TurnDirection => m_turnDirection;         // -1 left, +1 right, 0 not turning (this frame)
        public float TurnPlaybackSpeed => m_turnPlaybackSpeed; // turn clip playback rate for the current turn
        public float TurnSpeed => m_turnSpeed;

        /*----------------------------------------------------------------
        | --- Awake: Called when the script instance is being loaded --- |
        ----------------------------------------------------------------*/
        private void Awake()
        {
            m_controller = GetComponent<CharacterController>();
            m_animator = GetComponent<Animator>();
            m_health = GetComponent<HealthComponent>();
        }

        /*-------------------------------------------------------------------------------------------------
        | --- Drive: This frame's command: move (x strafe, y forward), degrees to turn, and the basis --- |
        -------------------------------------------------------------------------------------------------*/
        public void Drive(Vector2 move, float turnDegrees, float basisOffset)
        {
            m_commandMove = move;
            m_commandTurn = turnDegrees;
            m_commandBasisOffset = basisOffset;
        }

        /*-------------------------------------------------------------
        | --- ToggleWalking: Switches between walking and running --- |
        -------------------------------------------------------------*/
        public void ToggleWalking() => m_isWalking = !m_isWalking;

        /*-------------------------------------------------------------------------------------------------
        | --- RequestJump: Space was pressed this frame; jumps now, or later within the buffer/coyote --- |
        -------------------------------------------------------------------------------------------------*/
        public void RequestJump()
        {
            m_timeSinceJumpPressed = 0f;
        }

        /*-----------------------------------------
        | --- Update: Called upon every frame --- |
        -----------------------------------------*/
        private void Update()
        {
            bool alive = m_health == null || !m_health.IsDead;
            if (!alive)
                m_timeSinceJumpPressed = float.PositiveInfinity;    // the dead don't jump
            Tick(alive ? m_commandMove : Vector2.zero, alive ? m_commandTurn : 0f, m_commandBasisOffset, Time.deltaTime);

            // A command lasts one frame: nothing moves the Player once its controls stop sending
            m_commandMove = Vector2.zero;
            m_commandTurn = 0f;
            m_commandBasisOffset = 0f;
        }

        /*------------------------------------------------------------------------------------------------
        | --- Tick: Turn, then move (x strafe, y forward) relative to the facing plus a basis offset --- |
        ------------------------------------------------------------------------------------------------*/
        private void Tick(Vector2 move, float turnDegrees, float basisOffset, float deltaTime)
        {
            if (!Mathf.Approximately(turnDegrees, 0f))
                transform.Rotate(0f, turnDegrees, 0f);
            UpdateTurn(turnDegrees, deltaTime);

            Vector2 direction = move.sqrMagnitude > 1f ? move.normalized : move;
            float speed = MoveSpeed(direction);
            Vector3 local = new Vector3(direction.x, 0f, direction.y);
            m_planarVelocity = local.sqrMagnitude > 0f
                ? Quaternion.Euler(0f, Facing + basisOffset, 0f) * local.normalized * speed
                : Vector3.zero;

            // The Animator wants the direction relative to the facing, so the basis offset is folded in
            Vector3 relative = Quaternion.Euler(0f, basisOffset, 0f) * local;
            m_moveDirection = new Vector2(relative.x, relative.z);

            UpdateVertical(deltaTime);

            CollisionFlags hits = m_controller.Move((m_planarVelocity + Vector3.up * m_verticalSpeed) * deltaTime);
            if ((hits & CollisionFlags.Above) != 0 && m_verticalSpeed > 0f)
                m_verticalSpeed = 0f;                           // bumped a ceiling: start falling

            m_isGrounded = m_controller.isGrounded;
            m_timeAirborne = m_isGrounded ? 0f : m_timeAirborne + deltaTime;
            UpdateAnimator(speed);
        }

        /*---------------------------------------------------------------------------------------------
        | --- UpdateVertical: Jump if a recent press meets recent ground; otherwise stick or fall --- |
        ---------------------------------------------------------------------------------------------*/
        private void UpdateVertical(float deltaTime)
        {
            // Our own flag from last frame's move: the controller's stays stale after a Teleport,
            // which would let a press right after one jump in mid-air
            bool grounded = m_isGrounded;
            m_timeSinceGrounded = grounded ? 0f : m_timeSinceGrounded + deltaTime;

            // A press within the buffer, while on the ground or within coyote time of leaving it, jumps (never mid-rise)
            bool pressed = m_timeSinceJumpPressed <= m_jumpBuffer;
            bool onGround = m_timeSinceGrounded <= m_coyoteTime;
            m_jumpedThisFrame = pressed && onGround && m_verticalSpeed <= 0f;

            if (m_jumpedThisFrame)
            {
                m_verticalSpeed = Mathf.Sqrt(2f * m_jumpHeight * -m_gravity);
                m_timeSinceJumpPressed = float.PositiveInfinity;    // one press, one jump
                m_timeSinceGrounded = float.PositiveInfinity;       // no second jump from coyote time
            }
            else if (grounded && m_verticalSpeed < 0f)
            {
                m_verticalSpeed = kGroundedStick;
            }
            else
            {
                m_verticalSpeed += m_gravity * deltaTime;
            }

            m_timeSinceJumpPressed += deltaTime;
        }

        /*--------------------------------------------------------------------------------------------
        | --- MoveSpeed: Forward, strafe or backpedal by direction; walking is one speed for all --- |
        --------------------------------------------------------------------------------------------*/
        private float MoveSpeed(Vector2 direction)
        {
            if (direction.sqrMagnitude <= 0f)
                return 0f;
            if (m_isWalking)
                return m_walkSpeed;

            if (direction.y > 0f)
                return m_forwardSpeed;
            return direction.y < 0f ? m_backpedalSpeed : m_strafeSpeed;
        }

        /*---------------------------------------------------------------------------------------------------
        | --- ClipSpeed: The authored speed of the blend tree's clips for a direction, any of the eight --- |
        ---------------------------------------------------------------------------------------------------*/
        private float ClipSpeed(Vector2 direction)
        {
            if (direction.sqrMagnitude <= 0f)
                return m_isWalking ? m_walkClipSpeed : m_runClipSpeed;

            // The clip at each 45 degree slot, clockwise from forward: F, FR, R, BR, B, BL, L, FL
            float angle = Mathf.Repeat(Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg, 360f);
            float slot = angle / (360f / kDirections);
            int from = Mathf.FloorToInt(slot) % kDirections;
            int to = (from + 1) % kDirections;

            // Between two slots the blend tree mixes those two clips, so their speeds mix the same way
            return Mathf.Lerp(SlotClipSpeed(from), SlotClipSpeed(to), slot - Mathf.Floor(slot));
        }

        /*-------------------------------------------------------------------------------------------
        | --- SlotClipSpeed: The authored speed of the clip in one of the eight direction slots --- |
        -------------------------------------------------------------------------------------------*/
        private float SlotClipSpeed(int slot)
        {
            if (m_isWalking)
                return m_walkClipSpeed;

            if (slot == 2 || slot == 6)
                return m_strafeRunClipSpeed;        // right, left
            if (slot >= 3 && slot <= 5)
                return m_backpedalClipSpeed;        // back-right, back, back-left
            return m_runClipSpeed;                  // forward and the forward diagonals
        }

        /*--------------------------------------------------------------------------------------------------
        | --- UpdateTurn: Which way the character actually turned this frame, and how fast vs the clip --- |
        --------------------------------------------------------------------------------------------------*/
        private void UpdateTurn(float turnDegrees, float deltaTime)
        {
            bool turning = !Mathf.Approximately(turnDegrees, 0f) && deltaTime > 0f;
            m_turnDirection = turning ? Mathf.Sign(turnDegrees) : 0f;

            // The same idea as LocomotionSpeed: degrees per second turned / the clip's authored rate
            float rate = turning ? Mathf.Abs(turnDegrees) / deltaTime : 0f;
            m_turnPlaybackSpeed = turning ? rate / Mathf.Max(m_turnClipRate, kMinClipSpeed) : 1f;
        }

        /*-------------------------------------------------------------------------------------------------
        | --- UpdateAnimator: Speed, IsWalking, direction, and playback matched to the movement speed --- |
        -------------------------------------------------------------------------------------------------*/
        private void UpdateAnimator(float speed)
        {
            float clipSpeed = Mathf.Max(ClipSpeed(m_moveDirection), kMinClipSpeed);
            m_locomotionSpeed = speed > 0f ? speed / clipSpeed : 1f;

            if (m_animator == null || m_animator.runtimeAnimatorController == null)
                return;

            m_animator.SetFloat(kSpeed, speed);
            m_animator.SetBool(kIsWalking, m_isWalking);
            m_animator.SetFloat(kMoveX, m_moveDirection.x);
            m_animator.SetFloat(kMoveY, m_moveDirection.y);

            m_animator.SetFloat(kLocomotionSpeed, m_locomotionSpeed);
            m_animator.SetFloat(kTurn, m_turnDirection);
            m_animator.SetFloat(kTurnPlaybackSpeed, m_turnPlaybackSpeed);

            // Grounded is false on the takeoff frame itself, so Jump -> Land can't fire as the jump starts
            if (m_jumpedThisFrame)
                m_animator.SetTrigger(kJump);
            m_animator.SetBool(kIsGrounded, m_isGrounded && !m_jumpedThisFrame);
            m_animator.SetBool(kIsFalling, IsFalling);
        }

        /*-------------------------------------------------------------------------------------------------
        | --- Teleport: Moves the Player without the CharacterController undoing it, and stops motion --- |
        -------------------------------------------------------------------------------------------------*/
        public void Teleport(Vector3 position, float facing)
        {
            m_controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, facing, 0f));
            m_controller.enabled = true;

            m_planarVelocity = Vector3.zero;
            m_verticalSpeed = 0f;
            m_isGrounded = false;
            m_timeAirborne = 0f;
            m_timeSinceGrounded = float.PositiveInfinity;
            m_timeSinceJumpPressed = float.PositiveInfinity;
        }

        /*----------------------------------------------------------------
        | --- CaptureState: Capture the Player's position and facing --- |
        ----------------------------------------------------------------*/
        public JToken CaptureState()
        {
            return new JObject
            {
                ["position"] = transform.position.ToToken(),
                ["facing"] = Facing,
            };
        }

        /*-----------------------------------------------------------------------------------------------
        | --- RestoreState: Restore position and facing; unreadable data leaves the Player in place --- |
        -----------------------------------------------------------------------------------------------*/
        public void RestoreState(JToken state)
        {
            if (state is not JObject saved || !saved["position"].TryToVector3(out Vector3 position))
                return;

            float facing = saved["facing"] is JValue { Type: JTokenType.Float or JTokenType.Integer } savedFacing
                ? savedFacing.Value<float>()
                : Facing;

            Teleport(position, facing);
        }
    }
}