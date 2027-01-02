/*---------------------------
| File: PlayerControls.cs
| Author: Chandler Mays
----------------------------*/
using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
//---------------------------------
using PolyQuest.Core;
using PolyQuest.Input;

namespace PolyQuest.Player
{
    /* ---------------------------------------------------------------------------------------------
     * Role: Connects the keyboard and mouse to the Player and its orbit camera.                   *
     *       Sits on the Player Camera; the rules themselves live in PlayerControlRules.           *
     *                                                                                             *
     * Responsibilities:                                                                           *
     *      - Reads movement keys, Q/E, Jump, Dodge, the walk toggle, the mouse buttons and mouse. *
     *      - Runs them through PlayerControlRules each frame.                                     *
     *      - Commands the PlayerMotor and sets the CinemachineOrbitalFollow's angles.             *
     *      - Hides and locks the cursor while dragging, and puts it back where the drag started.  *
     *      - Reports left clicks on the world (for targeting later).                              *
     *      - Does nothing while input is locked (e.g. a conversation), ending any drag.           *
     * ------------------------------------------------------------------------------------------- */
    [DefaultExecutionOrder(-50)]        // before PlayerMotor, which carries out this frame's command
    [RequireComponent(typeof(CinemachineOrbitalFollow))]
    public class PlayerControls : MonoBehaviour
    {
        [Header("Mouse")]
        [Tooltip("How far (pixels) a left press may move and still count as a click.")]
        [SerializeField] private float m_dragThreshold = 6f;
        [Tooltip("Degrees turned per pixel of mouse movement while dragging.")]
        [SerializeField] private float m_lookSensitivity = 0.15f;

        [Header("After a Left Drag")]
        [Tooltip("Case A: how fast the character turns to the camera's direction when it starts moving, in degrees per second. 0 = instant.")]
        [SerializeField] private float m_alignTurnSpeed = 720f;
        [Tooltip("Case B: seconds the camera waits, while the Player keeps moving, before swinging back behind.")]
        [SerializeField] private float m_swingWait = 1f;
        [Tooltip("How fast the camera swings back behind the character, in degrees per second.")]
        [SerializeField] private float m_swingSpeed = 360f;

        private CinemachineOrbitalFollow m_orbit;
        private PlayerMotor m_motor;
        private PlayerControlRules m_rules;
        private bool m_cursorLocked;
        private Vector2 m_cursorRestorePosition;

        public event Action<Vector2> OnClicked;        // a left click on the world (not UI), in screen pixels

        public PlayerControlRules.DragMode Drag => m_rules?.Drag ?? PlayerControlRules.DragMode.kNone;

        /*----------------------------------------------------------------
        | --- Awake: Called when the script instance is being loaded --- |
        ----------------------------------------------------------------*/
        private void Awake()
        {
            m_orbit = GetComponent<CinemachineOrbitalFollow>();
        }

        /*-----------------------------------------------------
        | --- Start: Called before the first frame update --- |
        -----------------------------------------------------*/
        private void Start()
        {
            GameObject player = GameObject.FindWithTag("Player");
            m_motor = player != null ? player.GetComponent<PlayerMotor>() : null;
            Utilities.CheckForNull(m_motor, nameof(PlayerMotor));

            m_rules = new PlayerControlRules(BuildSettings(), m_orbit.VerticalAxis.Value);
            m_orbit.HorizontalAxis.Value = 0f;
        }

        /*-----------------------------------------
        | --- Update: Called upon every frame --- |
        -----------------------------------------*/
        private void Update()
        {
            if (m_motor == null || m_rules == null)
                return;

            if (InputManager.Instance == null || (InputGuard.Instance != null && InputGuard.Instance.IsInputLocked))
            {
                m_rules.Cancel();
                SetCursorLocked(false);
                return;
            }

            PolyQuestInputActions actions = InputManager.Instance.InputActions;
            if (actions.Gameplay.SetWalking.WasPressedThisFrame())
                m_motor.ToggleWalking();
            if (actions.Gameplay.Jump.WasPressedThisFrame())
                m_motor.RequestJump();                          // a fresh press each jump: holding doesn't repeat

            m_rules.SetSettings(BuildSettings());
            PlayerControlRules.Result result = m_rules.Tick(new PlayerControlRules.Input
            {
                Forward = actions.Gameplay.MoveForward.IsPressed(),
                Backward = actions.Gameplay.MoveBackward.IsPressed(),
                Left = actions.Gameplay.MoveLeft.IsPressed(),
                Right = actions.Gameplay.MoveRight.IsPressed(),
                Turn = actions.Gameplay.Turn.ReadValue<float>(),
                LeftButton = actions.Camera.Orbit.IsPressed(),
                RightButton = actions.Camera.Steer.IsPressed(),
                PressAllowed = !IsPointerOverUI(),
                Cursor = actions.Gameplay.MousePosition.ReadValue<Vector2>(),
                LookDelta = actions.Camera.Look.ReadValue<Vector2>(),
                DeltaTime = Time.deltaTime,
            });

            if (actions.Gameplay.Dodge.WasPressedThisFrame())
                m_motor.RequestDodge(result.Move);              // the held keys pick the direction
            m_motor.Drive(result.Move, result.CharacterTurn, result.MoveBasisOffset);
            m_orbit.HorizontalAxis.Value = Mathf.DeltaAngle(0f, result.CameraYawOffset);
            m_orbit.VerticalAxis.Value = result.Pitch;

            m_cursorRestorePosition = result.CursorRestorePosition;
            SetCursorLocked(result.CursorLocked);

            if (result.Clicked)
                OnClicked?.Invoke(result.ClickPosition);
        }

        /*--------------------------------------------------------------------------
        | --- BuildSettings: The rules' settings from the Inspector and Player --- |
        --------------------------------------------------------------------------*/
        private PlayerControlRules.Settings BuildSettings()
        {
            return new PlayerControlRules.Settings
            {
                DragThreshold = m_dragThreshold,
                LookSensitivity = m_lookSensitivity,
                PitchMin = m_orbit.VerticalAxis.Range.x,
                PitchMax = m_orbit.VerticalAxis.Range.y,
                TurnSpeed = m_motor.TurnSpeed,
                AlignTurnSpeed = m_alignTurnSpeed,
                SwingWait = m_swingWait,
                SwingSpeed = m_swingSpeed,
            };
        }

        /*--------------------------------------------------------------------------------------------
        | --- SetCursorLocked: Hide and lock the cursor, or show it again where the drag started --- |
        --------------------------------------------------------------------------------------------*/
        private void SetCursorLocked(bool locked)
        {
            if (locked == m_cursorLocked)
                return;

            m_cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
            if (!locked)
                Mouse.current?.WarpCursorPosition(m_cursorRestorePosition);
        }

        /*------------------------------------------------------------------
        | --- IsPointerOverUI: Whether the cursor is over a UI element --- |
        ------------------------------------------------------------------*/
        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        /*-----------------------------------------------------------------------------------
        | --- OnDisable: Never leave the cursor locked if the controls go away mid-drag --- |
        -----------------------------------------------------------------------------------*/
        private void OnDisable()
        {
            m_rules?.Cancel();
            SetCursorLocked(false);
        }

        /*---------------------------------------------------------------------
        | --- OnValidate: Keep the tunables non-negative in the Inspector --- |
        ---------------------------------------------------------------------*/
        private void OnValidate()
        {
            m_dragThreshold = Mathf.Max(0f, m_dragThreshold);
            m_lookSensitivity = Mathf.Max(0f, m_lookSensitivity);
            m_alignTurnSpeed = Mathf.Max(0f, m_alignTurnSpeed);
            m_swingWait = Mathf.Max(0f, m_swingWait);
            m_swingSpeed = Mathf.Max(1f, m_swingSpeed);
        }
    }
}