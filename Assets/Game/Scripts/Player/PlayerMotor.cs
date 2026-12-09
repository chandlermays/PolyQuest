/*---------------------------
| File: PlayerMotor.cs
| Author: Chandler Mays
----------------------------*/
using Newtonsoft.Json.Linq;
using UnityEngine;
//---------------------------------
using PolyQuest.Components;
using PolyQuest.Core;
using PolyQuest.Input;
using PolyQuest.Saving;

namespace PolyQuest.Player
{
    /* ---------------------------------------------------------------------------------------------
     * Role: Moves the Player with a CharacterController from the keyboard.                        *
     *                                                                                             *
     * Responsibilities:                                                                           *
     *      - W runs forward at full speed; S backs up and A/D strafe at the reduced speed.        *
     *      - Diagonals with W keep full speed; diagonals with S keep the reduced speed.           *
     *      - The character always keeps its facing; only Q/E turn it (in place, or in an arc).    *
     *      - Walking (the SetWalking toggle) scales every speed by the Walk Speed Fraction.       *
     *      - Keeps the character on the ground with gravity.                                      *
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

        public float Facing => transform.eulerAngles.y;
        public bool IsWalking => m_isWalking;
        public bool IsGrounded => m_controller != null && m_controller.isGrounded;
        public Vector3 PlanarVelocity => m_planarVelocity;

        /*-----------------------------------------------------------------
        | --- Awake: Called when the script instance is being loaded --- |
        -----------------------------------------------------------------*/
        private void Awake()
        {
            m_controller = GetComponent<CharacterController>();
            m_animator = GetComponent<Animator>();
            m_health = GetComponent<HealthComponent>();
        }

        /*------------------------------------------
        | --- Update: Called upon every frame --- |
        ------------------------------------------*/
        private void Update()
        {
            bool canAct = CanAct();
            Vector2 move = canAct ? Actions.Gameplay.WASD.ReadValue<Vector2>() : Vector2.zero;
            float turn = canAct ? Actions.Gameplay.Turn.ReadValue<float>() : 0f;
            if (canAct && Actions.Gameplay.SetWalking.WasPressedThisFrame())
                m_isWalking = !m_isWalking;

            Tick(move, turn, Time.deltaTime);
        }

        /*-----------------------------------------------------------------------------------------------
        | --- Tick: One step from a move vector (x strafe, y forward) and a turn axis (Q -1, E +1) --- |
        -----------------------------------------------------------------------------------------------*/
        private void Tick(Vector2 move, float turn, float deltaTime)
        {
            if (!Mathf.Approximately(turn, 0f))
                transform.Rotate(0f, turn * m_turnSpeed * deltaTime, 0f);

            m_moveDirection = move.sqrMagnitude > 1f ? move.normalized : move;
            float speed = MoveSpeed(m_moveDirection);
            Vector3 local = new Vector3(m_moveDirection.x, 0f, m_moveDirection.y);
            m_planarVelocity = local.sqrMagnitude > 0f
                ? transform.rotation * local.normalized * speed
                : Vector3.zero;

            m_verticalSpeed = m_controller.isGrounded && m_verticalSpeed < 0f
                ? kGroundedStick
                : m_verticalSpeed + m_gravity * deltaTime;

            m_controller.Move((m_planarVelocity + Vector3.up * m_verticalSpeed) * deltaTime);
            UpdateAnimator(speed);
        }

        /*----------------------------------------------------------------------------------------------------
        | --- MoveSpeed: Full speed for W (and diagonals with it), reduced otherwise; scaled by walking --- |
        ----------------------------------------------------------------------------------------------------*/
        private float MoveSpeed(Vector2 direction)
        {
            if (direction.sqrMagnitude <= 0f)
                return 0f;

            float speed = direction.y > 0f ? m_forwardSpeed : m_reducedSpeed;
            return m_isWalking ? speed * m_walkSpeedFraction : speed;
        }

        /*-----------------------------------------------------------------------------------------------
        | --- ClipSpeed: The authored speed of the clips the blend tree is playing for a direction --- |
        -----------------------------------------------------------------------------------------------*/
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

        /*--------------------------------------------------------------------------------------------------
        | --- UpdateAnimator: Speed, IsWalking, direction, and playback matched to the movement speed --- |
        --------------------------------------------------------------------------------------------------*/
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

        /*--------------------------------------------------------------------------------------------------
        | --- Teleport: Moves the Player without the CharacterController undoing it, and stops motion --- |
        --------------------------------------------------------------------------------------------------*/
        public void Teleport(Vector3 position, float facing)
        {
            m_controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, facing, 0f));
            m_controller.enabled = true;

            m_planarVelocity = Vector3.zero;
            m_verticalSpeed = 0f;
        }

        /*---------------------------------------------------------------------------------
        | --- CanAct: Input moves the Player only while alive and input isn't locked --- |
        ---------------------------------------------------------------------------------*/
        private bool CanAct()
        {
            if (InputManager.Instance == null)
                return false;
            if (m_health != null && m_health.IsDead)
                return false;
            return InputGuard.Instance == null || !InputGuard.Instance.IsInputLocked;
        }

        private static PolyQuestInputActions Actions => InputManager.Instance.InputActions;

        /*-----------------------------------------------------------------
        | --- CaptureState: Capture the Player's position and facing --- |
        -----------------------------------------------------------------*/
        public JToken CaptureState()
        {
            return new JObject
            {
                ["position"] = transform.position.ToToken(),
                ["facing"] = Facing,
            };
        }

        /*------------------------------------------------------------------------------------------------
        | --- RestoreState: Restore position and facing; unreadable data leaves the Player in place --- |
        ------------------------------------------------------------------------------------------------*/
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