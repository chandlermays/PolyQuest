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
        private const float kForwardSpeed = 5.31f;              // PlayerMotor's defaults
        private const float kStrafeSpeed = 3.25f;
        private const float kBackpedalSpeed = 1.898f;
        private const float kWalkSpeed = 1.446f;
        private const float kRunClipSpeed = 3.795f;             // the clips' authored speeds
        private const float kBackpedalClipSpeed = 1.898f;
        private const float kWalkClipSpeed = 1.898f;
        private const float kTurnSpeed = 180f;                  // Q/E, degrees per second
        private const float kTurnClipRate = 90f;                // the turn clips' authored rate
        private const float kSpeedTolerance = 0.05f;
        private const float kAngleTolerance = 0.5f;
        private const int kSettleFrames = 10;                   // lets the Player land on the ground first

        private Keyboard m_keyboard;
        private SliceTestRig m_rig;

        private PlayerMotor Motor => m_rig.Motor;

        // What a few frames of holding keys produced: the ground velocity and the clip playback rate
        private struct Sample
        {
            public Vector3 Velocity;
            public float Locomotion;
        }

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

        /*-------------------------------------------------------------------------------------------------------
        | --- Holding: Holds keys for a few frames, reports velocity and clip playback, then releases them --- |
        -------------------------------------------------------------------------------------------------------*/
        private IEnumerator Holding(System.Action<Sample> report, params KeyControl[] keys)
        {
            foreach (KeyControl key in keys)
                Press(key);
            yield return Frames(5);

            report(new Sample { Velocity = Motor.PlanarVelocity, Locomotion = Motor.LocomotionSpeed });

            foreach (KeyControl key in keys)
                Release(key);
            yield return Frames(2);
        }

        /*--------------------------------------------------------------
        | --- ToggleWalking: Presses and releases the walk toggle --- |
        --------------------------------------------------------------*/
        private IEnumerator ToggleWalking()
        {
            Press(m_keyboard.numpadMinusKey);
            yield return null;
            Release(m_keyboard.numpadMinusKey);
            yield return null;
        }

        /*----------------------------------------------------------------------------
        | --- FacingChange: How far the Player has turned from a yaw, in degrees --- |
        ----------------------------------------------------------------------------*/
        private float FacingChange(float from) => Mathf.DeltaAngle(from, Motor.Facing);


        /*---------------------------
        | --- Keyboard Movement --- |
        ---------------------------*/
        /*-------------------------------------------------------------------------------------------------------------------------
        | --- W_RunsAtTheForwardSpeed_AlongTheFacing: W moves the Player along its facing at the forward speed, feet matched --- |
        -------------------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("W moves the Player along its facing (not along world Z) at the forward speed, with the run clip played fast enough to match.")]
        public IEnumerator W_RunsAtTheForwardSpeed_AlongTheFacing()
        {
            m_rig.Build(facing: 90f);
            yield return Frames(kSettleFrames);
            Sample forward = default;

            yield return Holding(v => forward = v, m_keyboard.wKey);

            Assert.That(forward.Velocity.x, Is.EqualTo(kForwardSpeed).Within(kSpeedTolerance), "east, the way it faces");
            Assert.That(forward.Velocity.z, Is.EqualTo(0f).Within(kSpeedTolerance));
            Assert.That(forward.Locomotion, Is.EqualTo(kForwardSpeed / kRunClipSpeed).Within(0.01f), "feet matched");
        }

        /*-----------------------------------------------------------------------------------------------------------------------------
        | --- S_BackpedalsAtTheBackpedalSpeed_WithoutTurning: S backs the Player up at the backpedal speed, still facing forward --- |
        -----------------------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("S moves the Player backward at the backpedal speed without turning it around, with the walking-backwards clip matched.")]
        public IEnumerator S_BackpedalsAtTheBackpedalSpeed_WithoutTurning()
        {
            m_rig.Build(facing: 0f);
            yield return Frames(kSettleFrames);
            Sample back = default;

            yield return Holding(v => back = v, m_keyboard.sKey);

            Assert.That(back.Velocity.z, Is.EqualTo(-kBackpedalSpeed).Within(kSpeedTolerance));
            Assert.That(back.Locomotion, Is.EqualTo(kBackpedalSpeed / kBackpedalClipSpeed).Within(0.01f), "feet matched");
            Assert.That(FacingChange(0f), Is.EqualTo(0f).Within(kAngleTolerance), "still faces forward");
        }

        /*-----------------------------------------------------------------------------------------------------------------
        | --- A_StrafesAtTheStrafeSpeed_StillFacingForward: A strafes left at the strafe speed, still facing forward --- |
        -----------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("A strafes left at the strafe speed, still facing forward, with the strafe clip matched.")]
        public IEnumerator A_StrafesAtTheStrafeSpeed_StillFacingForward()
        {
            m_rig.Build(facing: 0f);
            yield return Frames(kSettleFrames);
            Sample strafe = default;

            yield return Holding(v => strafe = v, m_keyboard.aKey);

            Assert.That(strafe.Velocity.x, Is.EqualTo(-kStrafeSpeed).Within(kSpeedTolerance));
            Assert.That(strafe.Velocity.z, Is.EqualTo(0f).Within(kSpeedTolerance));
            Assert.That(strafe.Locomotion, Is.EqualTo(kStrafeSpeed / kRunClipSpeed).Within(0.01f), "feet matched");
            Assert.That(FacingChange(0f), Is.EqualTo(0f).Within(kAngleTolerance));
        }

        /*----------------------------------------------------------------------------------------------------------------------------------------
        | --- DiagonalsWithW_RunForward_DiagonalsWithS_Backpedal: W diagonals move at the forward speed, S diagonals at the backpedal speed --- |
        ----------------------------------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("A diagonal with W moves at the forward speed and a diagonal with S at the backpedal speed, each with its diagonal clip matched. Neither turns the Player.")]
        public IEnumerator DiagonalsWithW_RunForward_DiagonalsWithS_Backpedal()
        {
            m_rig.Build(facing: 0f);
            yield return Frames(kSettleFrames);
            Sample forwardLeft = default, backRight = default;

            yield return Holding(v => forwardLeft = v, m_keyboard.wKey, m_keyboard.aKey);
            yield return Holding(v => backRight = v, m_keyboard.sKey, m_keyboard.dKey);

            Assert.That(forwardLeft.Velocity.magnitude, Is.EqualTo(kForwardSpeed).Within(kSpeedTolerance));
            Assert.That(forwardLeft.Velocity.x < 0f && forwardLeft.Velocity.z > 0f, Is.True, "forward-left");
            Assert.That(forwardLeft.Locomotion, Is.EqualTo(kForwardSpeed / kRunClipSpeed).Within(0.01f), "forward diagonal clip matched");
            Assert.That(backRight.Velocity.magnitude, Is.EqualTo(kBackpedalSpeed).Within(kSpeedTolerance));
            Assert.That(backRight.Velocity.x > 0f && backRight.Velocity.z < 0f, Is.True, "back-right");
            Assert.That(backRight.Locomotion, Is.EqualTo(kBackpedalSpeed / kBackpedalClipSpeed).Within(0.01f), "back diagonal clip matched");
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

            Assert.That(whileS.z, Is.EqualTo(-kBackpedalSpeed).Within(kSpeedTolerance), "backs up while S is the last pressed");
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

        /*---------------------------------------------------------------------------------------------------------------------------
        | --- Walking_IsOneSpeedInEveryDirection: Walking moves at the walk speed every way, feet matched; toggling again runs --- |
        ---------------------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("With walking toggled on, forward, strafe, backward and diagonal all move at the one walk speed with the walk clips matched; toggling again runs.")]
        public IEnumerator Walking_IsOneSpeedInEveryDirection()
        {
            m_rig.Build(facing: 0f);
            yield return Frames(kSettleFrames);
            Sample forward = default, strafe = default, back = default, diagonal = default, running = default;

            yield return ToggleWalking();
            Assert.That(Motor.IsWalking, Is.True);
            yield return Holding(v => forward = v, m_keyboard.wKey);
            yield return Holding(v => strafe = v, m_keyboard.dKey);
            yield return Holding(v => back = v, m_keyboard.sKey);
            yield return Holding(v => diagonal = v, m_keyboard.sKey, m_keyboard.aKey);
            yield return ToggleWalking();
            yield return Holding(v => running = v, m_keyboard.wKey);

            foreach (Sample walking in new[] { forward, strafe, back, diagonal })
            {
                Assert.That(walking.Velocity.magnitude, Is.EqualTo(kWalkSpeed).Within(kSpeedTolerance));
                Assert.That(walking.Locomotion, Is.EqualTo(kWalkSpeed / kWalkClipSpeed).Within(0.01f), "walk clips matched");
            }
            Assert.That(running.Velocity.magnitude, Is.EqualTo(kForwardSpeed).Within(kSpeedTolerance), "toggled back to running");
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


        /*---------------------------
        | --- Turning in Place --- |
        ---------------------------*/
        /*----------------------------------------------------------------------------------------------------------------
        | --- TurningInPlace_SetsTurn_LeftRightAndNone: Q sets Turn to -1, E to +1, and releasing sets it back to 0 --- |
        ----------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Turning in place sets Turn from the actual turn: -1 while Q turns the Player left, +1 while E turns it right, and 0 once it stops.")]
        public IEnumerator TurningInPlace_SetsTurn_LeftRightAndNone()
        {
            m_rig.Build(facing: 0f);
            yield return Frames(kSettleFrames);

            Press(m_keyboard.qKey);
            yield return Frames(3);
            float whileQ = Motor.TurnDirection;
            Release(m_keyboard.qKey);
            yield return Frames(2);
            float afterQ = Motor.TurnDirection;
            Press(m_keyboard.eKey);
            yield return Frames(3);
            float whileE = Motor.TurnDirection;
            Release(m_keyboard.eKey);
            yield return Frames(2);

            Assert.That(whileQ, Is.EqualTo(-1f), "turning left");
            Assert.That(afterQ, Is.EqualTo(0f), "stopped");
            Assert.That(whileE, Is.EqualTo(1f), "turning right");
            Assert.That(Motor.TurnDirection, Is.EqualTo(0f), "stopped again");
        }

        /*---------------------------------------------------------------------------------------------------------------------------------------------
        | --- TurningInPlace_PlaysTheTurnClipAtTheTurnRate: Turn playback is the turn speed over the clip's rate (180 / 90 = 2), back to 1 after --- |
        ---------------------------------------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("While turning in place, the turn clip plays at the actual turn rate divided by its authored rate (180 / 90 = 2x); once the turn stops, playback is back to 1.")]
        public IEnumerator TurningInPlace_PlaysTheTurnClipAtTheTurnRate()
        {
            m_rig.Build(facing: 0f);
            yield return Frames(kSettleFrames);

            Press(m_keyboard.eKey);
            yield return Frames(3);
            float whileTurning = Motor.TurnPlaybackSpeed;
            Release(m_keyboard.eKey);
            yield return Frames(2);

            Assert.That(whileTurning, Is.EqualTo(kTurnSpeed / kTurnClipRate).Within(0.01f));
            Assert.That(Motor.TurnPlaybackSpeed, Is.EqualTo(1f), "not turning");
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