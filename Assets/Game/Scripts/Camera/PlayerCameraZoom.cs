/*---------------------------
| File: PlayerCameraZoom.cs
| Author: Chandler Mays
----------------------------*/
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
//---------------------------------
using PolyQuest.Input;

namespace PolyQuest.Core
{
    /* ---------------------------------------------------------------------------------------------
     * Role: Zooms the Player's orbit camera with the mouse wheel.                                 *
     *                                                                                             *
     * Responsibilities:                                                                           *
     *      - Each wheel notch moves the camera in or out by a step, between a min and max.        *
     *      - Eases the camera to the new distance instead of jumping.                             *
     *      - Ignores the wheel over UI (scrolling a list) and while input is locked.              *
     *      - Drives the Radius of a CinemachineOrbitalFollow on the same object.                  *
     * ------------------------------------------------------------------------------------------- */
    [RequireComponent(typeof(CinemachineOrbitalFollow))]
    public class PlayerCameraZoom : MonoBehaviour
    {
        [Tooltip("Closest the camera can zoom in, in metres from the character.")]
        [SerializeField] private float m_minDistance = 2.5f;
        [Tooltip("Farthest the camera can zoom out, in metres from the character.")]
        [SerializeField] private float m_maxDistance = 12f;
        [Tooltip("Distance when the scene starts.")]
        [SerializeField] private float m_startDistance = 7f;
        [Tooltip("Distance moved per wheel notch.")]
        [SerializeField] private float m_zoomStep = 1f;
        [Tooltip("Seconds the camera takes to ease to a new distance (0 = instant).")]
        [SerializeField] private float m_smoothTime = 0.1f;

        private const float kScrollNotch = 120f;       // one wheel notch in Input System scroll units on most mice

        private CinemachineOrbitalFollow m_orbit;
        private float m_targetDistance;
        private float m_zoomVelocity;

        public float TargetDistance => m_targetDistance;

        /*----------------------------------------------------------------
        | --- Awake: Called when the script instance is being loaded --- |
        ----------------------------------------------------------------*/
        private void Awake()
        {
            m_orbit = GetComponent<CinemachineOrbitalFollow>();
            m_targetDistance = Mathf.Clamp(m_startDistance, m_minDistance, m_maxDistance);
            m_orbit.Radius = m_targetDistance;
        }

        /*-----------------------------------------
        | --- Update: Called upon every frame --- |
        -----------------------------------------*/
        private void Update()
        {
            if (CanZoom())
            {
                float scroll = InputManager.Instance.InputActions.Camera.Zoom.ReadValue<float>();
                if (!Mathf.Approximately(scroll, 0f))
                {
                    // Scroll units differ by platform: big values count notches, small ones count as one notch
                    float notches = Mathf.Abs(scroll) >= kScrollNotch ? scroll / kScrollNotch : Mathf.Sign(scroll);
                    m_targetDistance = Mathf.Clamp(m_targetDistance - notches * m_zoomStep, m_minDistance, m_maxDistance);
                }
            }

            m_orbit.Radius = m_smoothTime > 0f
                ? Mathf.SmoothDamp(m_orbit.Radius, m_targetDistance, ref m_zoomVelocity, m_smoothTime)
                : m_targetDistance;
        }

        /*-----------------------------------------------------------------------------------
        | --- CanZoom: Not over UI, and not while input is locked (e.g. a conversation) --- |
        -----------------------------------------------------------------------------------*/
        private static bool CanZoom()
        {
            if (InputManager.Instance == null)
                return false;
            if (InputGuard.Instance != null && InputGuard.Instance.IsInputLocked)
                return false;
            return EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject();
        }

        /*---------------------------------------------------------------
        | --- OnValidate: Keep the limits in order in the Inspector --- |
        ---------------------------------------------------------------*/
        private void OnValidate()
        {
            m_minDistance = Mathf.Max(0.5f, m_minDistance);
            m_maxDistance = Mathf.Max(m_minDistance, m_maxDistance);
            m_zoomStep = Mathf.Max(0.01f, m_zoomStep);
            m_smoothTime = Mathf.Max(0f, m_smoothTime);
        }
    }
}