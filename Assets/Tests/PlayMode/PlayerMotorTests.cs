/*---------------------------
| File: PlayerMotorTests.cs
| Author: Chandler Mays
----------------------------*/
using System.Collections;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;
//---------------------------------
using PolyQuest.Player;
using PolyQuest.Saving;

namespace PolyQuest.Tests
{
    public class PlayerMotorTests : InputTestFixture
    {
        private const float kForwardSpeed = 5.66f;              // PlayerMotor's defaults
        private const float kReducedSpeed = 2.83f;
        private const float kWalkSpeedFraction = 0.5f;
        private const float kSpeedTolerance = 0.05f;
        private const float kAngleTolerance = 0.5f;
        private const int kSettleFrames = 10;                   // lets the Player land on the ground first

        private Keyboard m_keyboard;
        private SliceTestRig m_rig;

        private PlayerMotor Motor => m_rig.Motor;

        /*----------------------------------------------------------
        | --- Setup: A keyboard, then a rig built by each test --- |
        ----------------------------------------------------------*/
        public override void Setup()
        {
            base.Setup();
            m_keyboard = InputSystem.AddDevice<Keyboard>();
            m_rig = new SliceTestRig();
        }

        /*-------------------------------------------------------------------
        | --- TearDown: Release test fixtures and game object resources --- |
        -------------------------------------------------------------------*/
        public override void TearDown()
        {
            m_rig.Dispose();
            base.TearDown();
        }


        /*-----------------
        | --- Helpers --- |
        -----------------*/
        /*------------------------------------------
        | --- Frames: Waits a number of frames --- |
        ------------------------------------------*/
        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; ++i)
                yield return null;
        }

        /*-----------------------------------------------------------------------------------------------
        | --- Holding: Holds keys for a few frames, reports the ground velocity, then releases them --- |
        -----------------------------------------------------------------------------------------------*/
        private IEnumerator Holding(System.Action<Vector3> report, params KeyControl[] keys)
        {
            foreach (KeyControl key in keys)
                Press(key);
            yield return Frames(5);

            report(Motor.PlanarVelocity);

            foreach (KeyControl key in keys)
                Release(key);
            yield return Frames(2);
        }

        /*----------------------------------------------------------------------------
        | --- FacingChange: How far the Player has turned from a yaw, in degrees --- |
        ----------------------------------------------------------------------------*/
        private float FacingChange(float from) => Mathf.DeltaAngle(from, Motor.Facing);


        /*---------------------------
        | --- Keyboard Movement --- |
        ---------------------------*/
        /*-----------------------------------------------------------------------------------------------------------
        | --- W_RunsForwardAtFullSpeed_AlongTheFacing: W moves the Player along its facing at the forward speed --- |
        -----------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("W moves the Player along its facing (not along world Z) at the forward speed.")]
        public IEnumerator W_RunsForwardAtFullSpeed_AlongTheFacing()
        {
            m_rig.Build(facing: 90f);
            yield return Frames(kSettleFrames);
            Vector3 velocity = Vector3.zero;

            yield return Holding(v => velocity = v, m_keyboard.wKey);

            Assert.That(velocity.x, Is.EqualTo(kForwardSpeed).Within(kSpeedTolerance), "east, the way it faces");
            Assert.That(velocity.z, Is.EqualTo(0f).Within(kSpeedTolerance));
        }

        /*-----------------------------------------------------------------------------------------------------
        | --- S_BacksUpAtTheReducedSpeed_WithoutTurning: S moves the Player backward at the reduced speed --- |
        -----------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("S moves the Player backward at the reduced speed without turning it around.")]
        public IEnumerator S_BacksUpAtTheReducedSpeed_WithoutTurning()
        {
            m_rig.Build(facing: 0f);
            yield return Frames(kSettleFrames);
            Vector3 velocity = Vector3.zero;

            yield return Holding(v => velocity = v, m_keyboard.sKey);

            Assert.That(velocity.z, Is.EqualTo(-kReducedSpeed).Within(kSpeedTolerance));
            Assert.That(FacingChange(0f), Is.EqualTo(0f).Within(kAngleTolerance), "still faces forward");
        }

        /*------------------------------------------------------------------------------------------------
        | --- A_StrafesLeftAtTheReducedSpeed_StillFacingForward: A strafes left at the reduced speed --- |
        ------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("A strafes left at the reduced speed, still facing forward.")]
        public IEnumerator A_StrafesLeftAtTheReducedSpeed_StillFacingForward()
        {
            m_rig.Build(facing: 0f);
            yield return Frames(kSettleFrames);
            Vector3 velocity = Vector3.zero;

            yield return Holding(v => velocity = v, m_keyboard.aKey);

            Assert.That(velocity.x, Is.EqualTo(-kReducedSpeed).Within(kSpeedTolerance));
            Assert.That(velocity.z, Is.EqualTo(0f).Within(kSpeedTolerance));
            Assert.That(FacingChange(0f), Is.EqualTo(0f).Within(kAngleTolerance));
        }

        /*-----------------------------------------------------------------------------------------------------------------
        | --- DiagonalsWithW_AreFullSpeed_DiagonalsWithS_AreReduced: W+A runs at full speed, S+D at the reduced speed --- |
        -----------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("A diagonal with W moves at the full forward speed; a diagonal with S at the reduced speed. Neither turns the Player.")]
        public IEnumerator DiagonalsWithW_AreFullSpeed_DiagonalsWithS_AreReduced()
        {
            m_rig.Build(facing: 0f);
            yield return Frames(kSettleFrames);
            Vector3 forwardLeft = Vector3.zero, backRight = Vector3.zero;

            yield return Holding(v => forwardLeft = v, m_keyboard.wKey, m_keyboard.aKey);
            yield return Holding(v => backRight = v, m_keyboard.sKey, m_keyboard.dKey);

            Assert.That(forwardLeft.magnitude, Is.EqualTo(kForwardSpeed).Within(kSpeedTolerance));
            Assert.That(forwardLeft.x < 0f && forwardLeft.z > 0f, Is.True, "forward-left");
            Assert.That(backRight.magnitude, Is.EqualTo(kReducedSpeed).Within(kSpeedTolerance));
            Assert.That(backRight.x > 0f && backRight.z < 0f, Is.True, "back-right");
            Assert.That(FacingChange(0f), Is.EqualTo(0f).Within(kAngleTolerance));
        }

        /*-----------------------------------------------------------------------------------------------------------
        | --- OpposingKeys_TheLastPressedWins: With W held, pressing S backs up; releasing S runs forward again --- |
        -----------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("With W held, pressing S backs up until S is released, then the Player runs forward again; neither cancels the other.")]
        public IEnumerator OpposingKeys_TheLastPressedWins()
        {
            m_rig.Build(facing: 0f);
            yield return Frames(kSettleFrames);

            Press(m_keyboard.wKey);
            yield return Frames(3);
            Press(m_keyboard.sKey);
            yield return Frames(3);
            Vector3 whileS = Motor.PlanarVelocity;
            Release(m_keyboard.sKey);
            yield return Frames(3);
            Vector3 afterS = Motor.PlanarVelocity;

            Assert.That(whileS.z, Is.EqualTo(-kReducedSpeed).Within(kSpeedTolerance), "backs up while S is the last pressed");
            Assert.That(afterS.z, Is.EqualTo(kForwardSpeed).Within(kSpeedTolerance), "forward again once S is released");
        }

        /*----------------------------------------------------------------------------------------------
        | --- Q_TurnsLeftInPlace_E_TurnsRight: Q and E turn the Player in place, without moving it --- |
        ----------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Q turns the Player left and E turns it right, in place.")]
        public IEnumerator Q_TurnsLeftInPlace_E_TurnsRight()
        {
            m_rig.Build(facing: 0f);
            yield return Frames(kSettleFrames);
            Vector3 start = Motor.transform.position;

            Press(m_keyboard.qKey);
            yield return Frames(15);
            Release(m_keyboard.qKey);
            yield return null;
            float afterQ = FacingChange(0f);
            Press(m_keyboard.eKey);
            yield return Frames(30);
            Release(m_keyboard.eKey);
            yield return null;
            float afterE = FacingChange(0f);

            Assert.That(afterQ, Is.LessThan(-5f), "Q turned left");
            Assert.That(afterE, Is.GreaterThan(afterQ + 10f), "E turned right");
            Vector3 moved = Motor.transform.position - start;
            Assert.That(new Vector2(moved.x, moved.z).magnitude, Is.LessThan(0.01f), "in place");
        }

        /*--------------------------------------------------------------------------------------
        | --- W_WithQ_RunsInAnArc: Holding W and Q turns the Player while it keeps running --- |
        --------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Holding W and Q runs the Player in an arc: it turns left while moving forward along its new facing.")]
        public IEnumerator W_WithQ_RunsInAnArc()
        {
            m_rig.Build(facing: 0f);
            yield return Frames(kSettleFrames);
            Vector3 start = Motor.transform.position;

            Press(m_keyboard.wKey);
            Press(m_keyboard.qKey);
            yield return Frames(30);

            Assert.That(FacingChange(0f), Is.LessThan(-5f), "turned left");
            Assert.That(Vector3.Angle(Motor.PlanarVelocity, Motor.transform.forward), Is.LessThan(1f), "runs along its new facing");
            Vector3 moved = Motor.transform.position - start;
            Assert.That(moved.x, Is.LessThan(0f), "curved to the left");
            Assert.That(moved.z, Is.GreaterThan(0f), "still went forward");
        }

        /*-------------------------------------------------------------------------------------------------------
        | --- Walking_ScalesEverySpeed: With walking toggled on, every speed is scaled by the walk fraction --- |
        -------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Toggling walking on scales both the forward and the reduced speeds by the Walk Speed Fraction; toggling again runs.")]
        public IEnumerator Walking_ScalesEverySpeed()
        {
            m_rig.Build(facing: 0f);
            yield return Frames(kSettleFrames);
            Vector3 forward = Vector3.zero, strafe = Vector3.zero, running = Vector3.zero;

            Press(m_keyboard.numpadMinusKey);
            yield return null;
            Release(m_keyboard.numpadMinusKey);
            yield return null;
            Assert.That(Motor.IsWalking, Is.True);
            yield return Holding(v => forward = v, m_keyboard.wKey);
            yield return Holding(v => strafe = v, m_keyboard.dKey);
            Press(m_keyboard.numpadMinusKey);
            yield return null;
            Release(m_keyboard.numpadMinusKey);
            yield return Holding(v => running = v, m_keyboard.wKey);

            Assert.That(forward.magnitude, Is.EqualTo(kForwardSpeed * kWalkSpeedFraction).Within(kSpeedTolerance));
            Assert.That(strafe.magnitude, Is.EqualTo(kReducedSpeed * kWalkSpeedFraction).Within(kSpeedTolerance));
            Assert.That(running.magnitude, Is.EqualTo(kForwardSpeed).Within(kSpeedTolerance), "toggled back to running");
        }

        /*------------------------------------------------------------------------------------------------------
        | --- WhileInputIsLocked_KeysDoNothing: Locked input (e.g. a conversation) neither moves nor turns --- |
        ------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("While input is locked (e.g. during a conversation), WASD and Q/E neither move nor turn the Player.")]
        public IEnumerator WhileInputIsLocked_KeysDoNothing()
        {
            m_rig.Build(facing: 0f);
            yield return Frames(kSettleFrames);
            m_rig.Guard.LockInput();
            Vector3 start = Motor.transform.position;

            Press(m_keyboard.wKey);
            Press(m_keyboard.qKey);
            yield return Frames(10);

            Assert.That(Vector3.Distance(Motor.transform.position, start), Is.LessThan(0.01f));
            Assert.That(FacingChange(0f), Is.EqualTo(0f).Within(kAngleTolerance));
        }


        /*--------------------------------
        | --- Teleporting and Saving --- |
        --------------------------------*/
        /*-------------------------------------------------------------------------------------------------------------
        | --- RestoringASave_PutsThePlayerAtItsSavedPositionAndFacing: A restored save moves and turns the Player --- |
        -------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Restoring a save puts the Player at its saved position and facing, and the CharacterController doesn't undo it.")]
        public IEnumerator RestoringASave_PutsThePlayerAtItsSavedPositionAndFacing()
        {
            m_rig.Build();
            yield return Frames(kSettleFrames);

            Motor.RestoreState(new JObject { ["position"] = new Vector3(5f, 0f, 7f).ToToken(), ["facing"] = 135f });
            yield return Frames(3);

            Assert.That(Motor.transform.position.x, Is.EqualTo(5f).Within(0.01f));
            Assert.That(Motor.transform.position.z, Is.EqualTo(7f).Within(0.01f));
            Assert.That(FacingChange(135f), Is.EqualTo(0f).Within(kAngleTolerance));
        }

        /*------------------------------------------------------------------------------------------
        | --- UnreadableSave_LeavesThePlayerWhereItIs: A save that can't be read moves nothing --- |
        ------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("A save that can't be read leaves the Player where it is, never at the world origin.")]
        public IEnumerator UnreadableSave_LeavesThePlayerWhereItIs()
        {
            m_rig.Build();
            Motor.Teleport(new Vector3(3f, 0.05f, 4f), 0f);
            yield return Frames(kSettleFrames);

            Motor.RestoreState(new JObject { ["position"] = "not a position" });
            yield return Frames(2);

            Assert.That(Motor.transform.position.x, Is.EqualTo(3f).Within(0.01f));
            Assert.That(Motor.transform.position.z, Is.EqualTo(4f).Within(0.01f));
        }
    }
}