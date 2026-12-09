/*---------------------------
| File: PlayerCameraZoomTests.cs
| Author: Chandler Mays
----------------------------*/
using System.Collections;
using NUnit.Framework;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
//---------------------------------
using PolyQuest.Core;

namespace PolyQuest.Tests
{
    public class PlayerCameraZoomTests : InputTestFixture
    {
        private const float kStartDistance = 7f;        // PlayerCameraZoom's defaults
        private const float kMinDistance = 2.5f;
        private const float kMaxDistance = 12f;
        private const float kZoomStep = 1f;
        private const float kNotch = 120f;

        private Mouse m_mouse;
        private SliceTestRig m_rig;
        private PlayerCameraZoom m_zoom;

        private float Radius => m_zoom.GetComponent<CinemachineOrbitalFollow>().Radius;

        /*---------------------------------------------------------------------
        | --- Setup: A mouse, then the slice Player with its orbit camera --- |
        ---------------------------------------------------------------------*/
        public override void Setup()
        {
            base.Setup();
            m_mouse = InputSystem.AddDevice<Mouse>();
            m_rig = new SliceTestRig();
            m_rig.Build();
            m_zoom = m_rig.BuildCamera();
        }

        /*-------------------------------------------------------------------
        | --- TearDown: Release test fixtures and game object resources --- |
        -------------------------------------------------------------------*/
        public override void TearDown()
        {
            m_rig.Dispose();
            base.TearDown();
        }

        /*--------------------------------------------------------------------------
        | --- Scroll: Turns the wheel by some notches (positive = up, zoom in) --- |
        --------------------------------------------------------------------------*/
        private IEnumerator Scroll(int notches)
        {
            int direction = notches > 0 ? 1 : -1;
            for (int i = 0; i < Mathf.Abs(notches); ++i)
            {
                Set(m_mouse.scroll, new Vector2(0f, direction * kNotch));
                yield return null;
                yield return null;
            }
        }

        /*------------------------------------------
        | --- Frames: Waits a number of frames --- |
        ------------------------------------------*/
        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; ++i)
                yield return null;
        }


        /*----------------------------------------------------------------------------------------------------------------
        | --- WheelUp_ZoomsIn_WheelDown_ZoomsOut_OneStepPerNotch: Each notch moves the camera one step, easing there --- |
        ----------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Each wheel notch up zooms in by one step and each notch down zooms out by one; the camera eases to the new distance.")]
        public IEnumerator WheelUp_ZoomsIn_WheelDown_ZoomsOut_OneStepPerNotch()
        {
            yield return Frames(2);

            yield return Scroll(1);
            float afterIn = m_zoom.TargetDistance;
            yield return Scroll(-3);
            yield return Frames(60);

            Assert.That(afterIn, Is.EqualTo(kStartDistance - kZoomStep).Within(0.001f));
            Assert.That(m_zoom.TargetDistance, Is.EqualTo(kStartDistance + 2f * kZoomStep).Within(0.001f));
            Assert.That(Radius, Is.EqualTo(m_zoom.TargetDistance).Within(0.01f), "eased all the way there");
        }

        /*---------------------------------------------------------------------------------------------
        | --- Zoom_StopsAtTheMinimumAndMaximum: The wheel can't move the camera past either limit --- |
        ---------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Zooming stops at the minimum and maximum distances, however far the wheel is turned.")]
        public IEnumerator Zoom_StopsAtTheMinimumAndMaximum()
        {
            yield return Frames(2);

            yield return Scroll(20);
            float closest = m_zoom.TargetDistance;
            yield return Scroll(-30);

            Assert.That(closest, Is.EqualTo(kMinDistance).Within(0.001f));
            Assert.That(m_zoom.TargetDistance, Is.EqualTo(kMaxDistance).Within(0.001f));
        }

        /*---------------------------------------------------------------------------------------------------
        | --- WhileInputIsLocked_TheWheelDoesNotZoom: During a conversation the wheel leaves the camera --- |
        ---------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("While input is locked (e.g. during a conversation), the wheel doesn't zoom.")]
        public IEnumerator WhileInputIsLocked_TheWheelDoesNotZoom()
        {
            yield return Frames(2);
            m_rig.Guard.LockInput();

            yield return Scroll(3);

            Assert.That(m_zoom.TargetDistance, Is.EqualTo(kStartDistance).Within(0.001f));
        }
    }
}