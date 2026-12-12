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
     *      - Forward (and diagonals with it) at full speed; back, strafe and back diagonals at    *
     *        the reduced speed.                                                                   *
     *      - Turns only when told to (Q/E, steering, or turning to the camera).                   *
     *      - Moves relative to its facing, or to a basis offset from it (turning to the camera).  *
     *      - Walking scales every speed by the Walk Speed Fraction.                               *
     *      - Keeps the character on the ground with gravity; does nothing once dead.              *
     *      - Feeds the Animator: Speed, IsWalking, MoveX/MoveY (direction) and LocomotionSpeed    *
     *        (clip playback matched to movement speed, so feet don't slide).                      *
     *      - Teleports safely and saves its position and facing.                                  *
     * ------------------------------------------------------------------------------------------- */
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour, ISaveable
    {
        [Header("Speeds")]
        [Tooltip("Running forward (W, and diagonals with W), in metres per second.")]
        [SerializeField] private float m_forwardSpeed = 5.66f;
        [Tooltip("Backing up (S), strafing (A/D) and diagonals with S, in metres per second.")]
        [SerializeField] private float m_reducedSpeed = 2.83f;
        [Tooltip("Q/E turn speed, in degrees per second.")]
        [SerializeField] private float m_turnSpeed = 180f;
        [Tooltip("Every speed is multiplied by this while walking.")]
        [Range(0.1f, 1f)][SerializeField] private float m_walkSpeedFraction = 0.5f;

        [Header("Clip Speeds (metres per second each clip is authored at)")]
        [Tooltip("Run tree, forward clip.")]
        [SerializeField] private float m_runClipSpeed = 5.66f;
        [Tooltip("Run tree, jog strafe clips.")]
        [SerializeField] private float m_runStrafeClipSpeed = 2.83f;
        [Tooltip("Walk tree, forward clip.")]
        [SerializeField] private float m_walkClipSpeed = 2.83f;
        [Tooltip("Walk tree, walking strafe clips.")]
        [SerializeField] private float m_walkStrafeClipSpeed = 1.415f;
        [Tooltip("The walking-backwards clip, used by S in both trees.")]
        [SerializeField] private float m_backpedalClipSpeed = 1.415f;

        [Header("Gravity")]
        [SerializeField] private float m_gravity = -20f;

        private const float kGroundedStick = -2f;       // keeps the controller pressed onto slopes and steps
        private const float kMinClipSpeed = 0.01f;

        private static readonly int kSpeed = Animator.StringToHash("Speed");
        private static readonly int kMoveX = Animator.StringToHash("MoveX");
        private static readonly int kMoveY = Animator.StringToHash("MoveY");
        private static readonly int kIsWalking = Animator.StringToHash("IsWalking");
        private static readonly int kLocomotionSpeed = Animator.StringToHash("LocomotionSpeed");

        private CharacterController m_controller;
        private Animator m_animator;
        private HealthComponent m_health;

        private Vector3 m_planarVelocity;
        private Vector2 m_moveDirection;                // the held direction in the character's frame (x right, y forward)
        private float m_verticalSpeed;
        private bool m_isWalking;

        private Vector2 m_commandMove;
        private float m_commandTurn;
        private float m_commandBasisOffset;

        public float Facing => transform.eulerAngles.y;
        public bool IsWalking => m_isWalking;
        public bool IsGrounded => m_controller != null && m_controller.isGrounded;
        public Vector3 PlanarVelocity => m_planarVelocity;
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

        /*-----------------------------------------
        | --- Update: Called upon every frame --- |
        -----------------------------------------*/
        private void Update()
        {
            bool alive = m_health == null || !m_health.IsDead;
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

            Vector2 direction = move.sqrMagnitude > 1f ? move.normalized : move;
            float speed = MoveSpeed(direction);
            Vector3 local = new Vector3(direction.x, 0f, direction.y);
            m_planarVelocity = local.sqrMagnitude > 0f
                ? Quaternion.Euler(0f, Facing + basisOffset, 0f) * local.normalized * speed
                : Vector3.zero;

            // The Animator wants the direction relative to the facing, so the basis offset is folded in
            Vector3 relative = Quaternion.Euler(0f, basisOffset, 0f) * local;
            m_moveDirection = new Vector2(relative.x, relative.z);

            m_verticalSpeed = m_controller.isGrounded && m_verticalSpeed < 0f
                ? kGroundedStick
                : m_verticalSpeed + m_gravity * deltaTime;

            m_controller.Move((m_planarVelocity + Vector3.up * m_verticalSpeed) * deltaTime);
            UpdateAnimator(speed);
        }

        /*---------------------------------------------------------------------------------------------------
        | --- MoveSpeed: Full speed for W (and diagonals with it), reduced otherwise; scaled by walking --- |
        ---------------------------------------------------------------------------------------------------*/
        private float MoveSpeed(Vector2 direction)
        {
            if (direction.sqrMagnitude <= 0f)
                return 0f;

            float speed = direction.y > 0f ? m_forwardSpeed : m_reducedSpeed;
            return m_isWalking ? speed * m_walkSpeedFraction : speed;
        }

        /*----------------------------------------------------------------------------------------------
        | --- ClipSpeed: The authored speed of the clips the blend tree is playing for a direction --- |
        ----------------------------------------------------------------------------------------------*/
        private float ClipSpeed(Vector2 direction)
        {
            float sideways = m_isWalking ? m_walkStrafeClipSpeed : m_runStrafeClipSpeed;
            float alongFacing = direction.y < 0f
                ? m_backpedalClipSpeed
                : (m_isWalking ? m_walkClipSpeed : m_runClipSpeed);

            // Weight the forward/backward clip against the strafe clip as the blend tree does
            float total = Mathf.Abs(direction.x) + Mathf.Abs(direction.y);
            float forwardWeight = total > 0f ? Mathf.Abs(direction.y) / total : 1f;
            return Mathf.Lerp(sideways, alongFacing, forwardWeight);
        }

        /*-------------------------------------------------------------------------------------------------
        | --- UpdateAnimator: Speed, IsWalking, direction, and playback matched to the movement speed --- |
        -------------------------------------------------------------------------------------------------*/
        private void UpdateAnimator(float speed)
        {
            if (m_animator == null || m_animator.runtimeAnimatorController == null)
                return;

            m_animator.SetFloat(kSpeed, speed);
            m_animator.SetBool(kIsWalking, m_isWalking);
            m_animator.SetFloat(kMoveX, m_moveDirection.x);
            m_animator.SetFloat(kMoveY, m_moveDirection.y);

            float clipSpeed = Mathf.Max(ClipSpeed(m_moveDirection), kMinClipSpeed);
            m_animator.SetFloat(kLocomotionSpeed, speed > 0f ? speed / clipSpeed : 1f);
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