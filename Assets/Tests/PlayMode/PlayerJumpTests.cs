/*---------------------------
| File: PlayerJumpTests.cs
| Author: Chandler Mays
----------------------------*/
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
//---------------------------------
using PolyQuest.Player;

namespace PolyQuest.Tests
{
    // Step 4: jumping and falling on the slice Player, driven from the keyboard through PlayerControls.
    // Frames run at a fixed 60 fps (SliceTestRig), so every timing below is exact.
    public class PlayerJumpTests : InputTestFixture
    {
        private const float kJumpHeight = 1.2f;                 // PlayerMotor's defaults
        private const float kJumpBuffer = 0.1f;
        private const float kCoyoteTime = 0.1f;
        private const float kFallDelay = 0.2f;
        private const float kForwardSpeed = 5.31f;
        private const float kStrafeSpeed = 3.25f;
        private const float kBackpedalSpeed = 1.898f;
        private const float kWalkSpeed = 1.446f;
        private const float kHeightTolerance = 0.1f;
        private const float kSpeedTolerance = 0.05f;
        private const int kSettleFrames = 10;
        private const float kLedgeTop = 1f;                     // a ledge whose edge is at z = 0
        private const float kHighLedge = 2f;                    // long enough a fall to outlast the buffer and fall delay

        private Keyboard m_keyboard;
        private SliceTestRig m_rig;
        private PlayerRig m_playerRig;                          // only the dead-player test builds the real prefab
        private GameObject m_extraCamera;
        private GameObject m_killer;

        // The CharacterController rests a few centimetres higher or lower depending on how fast it lands
        private const float kOnGroundTolerance = 0.05f;
        // Anything under this is resting on the ground; any jump rises over a metre
        private const float kNoJump = 0.1f;

        private float m_ground;                                 // the settled height on the flat ground (one skin width up)

        private PlayerMotor Motor => m_rig.Motor;
        private float Height => Motor.transform.position.y;
        private float AboveGround => Height - m_ground;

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
            // Cleaned up here, not in the test, so a failing test can't leave its singletons behind for the next one
            if (m_killer != null) Object.DestroyImmediate(m_killer);
            if (m_extraCamera != null) Object.DestroyImmediate(m_extraCamera);
            m_playerRig?.Dispose();
            m_playerRig = null;
            m_rig.Dispose();
            LogAssert.ignoreFailingMessages = false;            // global: never let it hide errors in later tests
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

        /*----------------------------------------------------------------
        | --- Seconds: How many 60 fps frames a number of seconds is --- |
        ----------------------------------------------------------------*/
        private static int Seconds(float seconds) => Mathf.RoundToInt(seconds / SliceTestRig.kFrameTime);

        /*--------------------------------------------------------------
        | --- TapSpace: Presses Space for one frame, then releases --- |
        --------------------------------------------------------------*/
        private IEnumerator TapSpace()
        {
            Press(m_keyboard.spaceKey);
            yield return null;
            Release(m_keyboard.spaceKey);
        }

        /*-----------------------------------------------------------------------------------
        | --- PeakOver: Waits some frames, returning (through report) the highest point --- |
        -----------------------------------------------------------------------------------*/
        private IEnumerator PeakOver(int frames, System.Action<float> report)
        {
            float peak = Height;
            for (int i = 0; i < frames; ++i)
            {
                yield return null;
                peak = Mathf.Max(peak, Height);
            }
            report(peak);
        }

        /*--------------------------------------------------------------------------------------------------
        | --- BuildOnGround: The Player settled on the flat ground, remembering the height it rests at --- |
        --------------------------------------------------------------------------------------------------*/
        private IEnumerator BuildOnGround(float facing = 0f)
        {
            m_rig.Build(facing);
            yield return Frames(kSettleFrames);
            m_ground = Height;
        }

        /*------------------------------------------------------------------------------------------------------------
        | --- DropFromOneMetre: Lifts the Player 1 m above the ground and waits most of the fall, still airborne --- |
        ------------------------------------------------------------------------------------------------------------*/
        private IEnumerator DropFromOneMetre()
        {
            Motor.Teleport(new Vector3(0f, m_ground + 1f, 0f), 0f);  // about 0.32 s of falling
            yield return Frames(Seconds(0.25f));
            Assert.That(Motor.IsAirborne, Is.True, "fixture: still falling, about 0.07 s from landing");
        }

        /*-------------------------------------------------------------
        | --- ToggleWalking: Presses and releases the walk toggle --- |
        -------------------------------------------------------------*/
        private IEnumerator ToggleWalking()
        {
            Press(m_keyboard.numpadMinusKey);
            yield return null;
            Release(m_keyboard.numpadMinusKey);
            yield return null;
        }

        /*---------------------------------------------------------------------------------------
        | --- BuildOnLedge: The Player standing near the edge of a 1 m ledge, facing off it --- |
        ---------------------------------------------------------------------------------------*/
        private IEnumerator BuildOnLedge(float ledgeHeight = kLedgeTop)
        {
            m_rig.Build(facing: 0f);
            m_rig.Box("Ledge", new Vector3(0f, ledgeHeight * 0.5f, -5f), new Vector3(4f, ledgeHeight, 10f));
            Motor.Teleport(new Vector3(0f, ledgeHeight + 0.05f, -0.5f), 0f);
            yield return Frames(kSettleFrames);
        }

        /*-----------------------------------------------------------------------------------
        | --- RunOffTheEdge: Holds W until the Player has left the ledge (W stays held) --- |
        -----------------------------------------------------------------------------------*/
        private IEnumerator RunOffTheEdge()
        {
            Press(m_keyboard.wKey);
            for (int guard = 0; Motor.IsGrounded; ++guard)
            {
                Assert.That(guard, Is.LessThan(120), "fixture: never ran off the ledge");
                yield return null;
            }
        }

        /*--------------------------------------------------------------------------------------
        | --- SetMotorSetting: Sets one of PlayerMotor's tunables (e.g. switching one off) --- |
        --------------------------------------------------------------------------------------*/
        private void SetMotorSetting(string field, float value)
        {
            FieldInfo info = typeof(PlayerMotor).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(info, Is.Not.Null, $"PlayerMotor has no setting '{field}'");
            info.SetValue(Motor, value);
        }


        /*-----------------
        | --- Jumping --- |
        -----------------*/
        /*-----------------------------------------------------------------------------------------------------------
        | --- Space_JumpsToTheJumpHeight_AndLands: Space leaves the ground at once, peaks near 1.2 m, and lands --- |
        -----------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Space leaves the ground at once, peaks near the jump height, and lands; the Player reports being airborne only while off the ground.")]
        public IEnumerator Space_JumpsToTheJumpHeight_AndLands()
        {
            yield return BuildOnGround();
            bool airborneBefore = Motor.IsAirborne;

            yield return TapSpace();
            bool airborneAfterPress = Motor.IsAirborne;
            float peak = 0f;
            yield return PeakOver(Seconds(1.2f), p => peak = p);

            Assert.That(airborneBefore, Is.False);
            Assert.That(airborneAfterPress, Is.True, "left the ground on the press");
            Assert.That(peak - m_ground, Is.EqualTo(kJumpHeight).Within(kHeightTolerance));
            Assert.That(Motor.IsAirborne, Is.False, "landed");
            Assert.That(AboveGround, Is.EqualTo(0f).Within(kOnGroundTolerance));
        }

        /*-------------------------------------------------------------------------------------------------
        | --- HoldingSpace_JumpsOnlyOnce: Each jump needs a fresh press; holding Space doesn't repeat --- |
        -------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Holding Space jumps once: after landing the Player stays on the ground until Space is pressed again.")]
        public IEnumerator HoldingSpace_JumpsOnlyOnce()
        {
            yield return BuildOnGround();

            Press(m_keyboard.spaceKey);
            yield return Frames(Seconds(1f));                   // up and back down, still holding
            float highestAfterLanding = 0f;
            yield return PeakOver(Seconds(0.6f), p => highestAfterLanding = p);

            Assert.That(highestAfterLanding - m_ground, Is.LessThan(kNoJump), "no second jump while held");
            Assert.That(Motor.IsAirborne, Is.False);
        }

        /*-----------------------------------------------------------------------------------------------------------------
        | --- JumpPressedJustBeforeLanding_JumpsOnLanding: The jump buffer remembers a press made just before landing --- |
        -----------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("A jump pressed just before landing (within the jump buffer) jumps as soon as the Player lands.")]
        public IEnumerator JumpPressedJustBeforeLanding_JumpsOnLanding()
        {
            yield return BuildOnGround();
            yield return DropFromOneMetre();

            yield return TapSpace();
            float peak = 0f;
            yield return PeakOver(Seconds(0.8f), p => peak = p);

            Assert.That(peak - m_ground, Is.GreaterThan(kJumpHeight * 0.75f));
        }

        /*---------------------------------------------------------------------------------------------------------
        | --- APressLongBeforeLanding_IsForgotten: A press older than the jump buffer doesn't jump on landing --- |
        ---------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("A jump pressed long before landing (more than the jump buffer) is forgotten: the Player lands and stays down.")]
        public IEnumerator APressLongBeforeLanding_IsForgotten()
        {
            yield return BuildOnGround();
            Motor.Teleport(new Vector3(0f, m_ground + 1f, 0f), 0f);    // about 0.32 s of falling: longer than the buffer

            yield return TapSpace();
            yield return Frames(Seconds(0.5f));
            float highestAfterLanding = 0f;
            yield return PeakOver(Seconds(0.5f), p => highestAfterLanding = p);

            Assert.That(highestAfterLanding - m_ground, Is.LessThan(kNoJump), "no jump on landing");
        }

        /*--------------------------------------------------------------------------------------------------------
        | --- JumpJustAfterLeavingAnEdge_StillJumps: Coyote time: a press just after running off still jumps --- |
        --------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("A jump pressed just after running off an edge (within coyote time) still jumps.")]
        public IEnumerator JumpJustAfterLeavingAnEdge_StillJumps()
        {
            yield return BuildOnLedge();

            yield return RunOffTheEdge();
            yield return TapSpace();
            float peak = 0f;
            yield return PeakOver(Seconds(0.5f), p => peak = p);

            Assert.That(peak - kLedgeTop, Is.GreaterThan(kJumpHeight * 0.75f), "jumped instead of falling");
        }

        /*---------------------------------------------------------------------------------------------------
        | --- JumpLongAfterLeavingAnEdge_DoesNothing: Past coyote time, a press in the air doesn't jump --- |
        ---------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("A jump pressed well after running off an edge (past coyote time) does nothing: the Player keeps falling.")]
        public IEnumerator JumpLongAfterLeavingAnEdge_DoesNothing()
        {
            yield return BuildOnLedge(kHighLedge);

            yield return RunOffTheEdge();
            yield return Frames(Seconds(0.15f));
            float before = Height;
            yield return TapSpace();
            float peak = 0f;
            yield return PeakOver(Seconds(0.3f), p => peak = p);

            Assert.That(peak, Is.LessThanOrEqualTo(before + 0.01f), "no jump in mid-air");
        }

        /*----------------------------------------------------------------------------------------------------
        | --- JumpBufferZero_SwitchesItOff: With the buffer at 0, a press just before landing is ignored --- |
        ----------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("With the jump buffer set to 0, a press just before landing doesn't jump on landing.")]
        public IEnumerator JumpBufferZero_SwitchesItOff()
        {
            yield return BuildOnGround();
            SetMotorSetting("m_jumpBuffer", 0f);
            yield return DropFromOneMetre();

            yield return TapSpace();
            yield return Frames(Seconds(0.2f));                 // landed by now
            float highestAfterLanding = 0f;
            yield return PeakOver(Seconds(0.5f), p => highestAfterLanding = p);

            Assert.That(highestAfterLanding - m_ground, Is.LessThan(kNoJump));
        }

        /*------------------------------------------------------------------------------------------------
        | --- CoyoteTimeZero_SwitchesItOff: With coyote time at 0, a press just after the edge falls --- |
        ------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("With coyote time set to 0, a press just after running off an edge doesn't jump.")]
        public IEnumerator CoyoteTimeZero_SwitchesItOff()
        {
            yield return BuildOnLedge(kHighLedge);
            SetMotorSetting("m_coyoteTime", 0f);

            yield return RunOffTheEdge();
            float before = Height;
            yield return TapSpace();
            float peak = 0f;
            yield return PeakOver(Seconds(0.3f), p => peak = p);

            Assert.That(peak, Is.LessThanOrEqualTo(before + 0.01f));
        }

        /*-----------------------------------------------------------------------------------------
        | --- WhileInputIsLocked_SpaceDoesNotJump: Jumping does nothing while input is locked --- |
        -----------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("While input is locked (e.g. during a conversation), Space doesn't jump.")]
        public IEnumerator WhileInputIsLocked_SpaceDoesNotJump()
        {
            yield return BuildOnGround();
            m_rig.Guard.LockInput();

            yield return TapSpace();
            float peak = 0f;
            yield return PeakOver(Seconds(0.4f), p => peak = p);

            Assert.That(peak - m_ground, Is.LessThan(kNoJump));
        }

        /*------------------------------------------------------------------------------
        | --- ADeadPlayer_CannotJump: Once the Player has died, Space does nothing --- |
        ------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Once the Player has died, Space doesn't jump. Uses the real slice Player prefab, which has health.")]
        public IEnumerator ADeadPlayer_CannotJump()
        {
            // The slice prefab still logs its known null errors (CombatComponent looks for the removed
            // MovementComponent) until the core refactor; they aren't what this test checks
            LogAssert.ignoreFailingMessages = true;

            m_playerRig = new PlayerRig(PlayerRig.kSlicePlayerPrefab);
            GameObject player = m_playerRig.Player;
            m_extraCamera = new GameObject("Player Camera");
            m_extraCamera.AddComponent<Unity.Cinemachine.CinemachineCamera>().Target.TrackingTarget = player.transform;
            m_extraCamera.AddComponent<Unity.Cinemachine.CinemachineOrbitalFollow>();
            m_extraCamera.AddComponent<PlayerControls>();
            m_killer = new GameObject("Killer");
            yield return Frames(kSettleFrames);
            float ground = player.transform.position.y;

            m_playerRig.Health.TakeDamage(m_killer, 1_000_000f);
            yield return null;
            Assert.That(m_playerRig.Health.IsDead, Is.True, "fixture: the Player died");
            yield return TapSpace();
            float peak = ground;
            for (int i = 0; i < Seconds(0.4f); ++i)
            {
                yield return null;
                peak = Mathf.Max(peak, player.transform.position.y);
            }

            Assert.That(peak - ground, Is.LessThan(kNoJump));
        }


        /*---------------------------
        | --- Moving in the Air --- |
        ---------------------------*/
        /*----------------------------------------------------------------------------------------------------------
        | --- AirControl_IsFullAndInstant: In the air, keys move at the ground speeds at once and stop at once --- |
        ----------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("In the air, movement follows the ground rules instantly: W reaches the forward speed at once, D the strafe speed, S the backpedal speed, and releasing every key stops horizontal movement at once.")]
        public IEnumerator AirControl_IsFullAndInstant()
        {
            yield return BuildOnGround(facing: 0f);
            yield return TapSpace();
            yield return Frames(2);

            Press(m_keyboard.wKey);
            yield return Frames(2);
            Vector3 forward = Motor.PlanarVelocity;
            bool airborneForward = Motor.IsAirborne;
            Release(m_keyboard.wKey);
            yield return null;                                  // one key at a time: a same-frame swap can leave the old key read as held
            Press(m_keyboard.dKey);
            yield return Frames(2);
            Vector3 strafe = Motor.PlanarVelocity;
            Release(m_keyboard.dKey);
            yield return null;                                  // one key at a time: a same-frame swap can leave the old key read as held
            Press(m_keyboard.sKey);
            yield return Frames(2);
            Vector3 back = Motor.PlanarVelocity;
            Release(m_keyboard.sKey);
            yield return Frames(2);
            Vector3 stopped = Motor.PlanarVelocity;
            bool airborneAtEnd = Motor.IsAirborne;

            Assert.That(airborneForward && airborneAtEnd, Is.True, "fixture: all of it happened in the air");
            Assert.That(forward.z, Is.EqualTo(kForwardSpeed).Within(kSpeedTolerance), "full forward speed at once");
            Assert.That(strafe.x, Is.EqualTo(kStrafeSpeed).Within(kSpeedTolerance), "full strafe speed at once");
            Assert.That(back.z, Is.EqualTo(-kBackpedalSpeed).Within(kSpeedTolerance),
                $"backpedal speed at once, straight back (velocity {back}, facing {Motor.Facing})");
            Assert.That(back.x, Is.EqualTo(0f).Within(kSpeedTolerance), "nothing sideways once D is released");
            Assert.That(stopped.magnitude, Is.LessThan(0.01f), "stops at once");
        }

        /*-----------------------------------------------------------------------------------------------------------------
        | --- S_InTheAir_BackpedalsAtTheBackpedalSpeed: S alone in the air moves straight back at the backpedal speed --- |
        -----------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Holding S alone in the air moves the Player straight back at the backpedal speed, still facing forward.")]
        public IEnumerator S_InTheAir_BackpedalsAtTheBackpedalSpeed()
        {
            yield return BuildOnGround(facing: 0f);
            yield return TapSpace();
            Press(m_keyboard.sKey);
            yield return Frames(3);

            Assert.That(Motor.IsAirborne, Is.True, "fixture: in the air");
            Assert.That(Motor.PlanarVelocity.z, Is.EqualTo(-kBackpedalSpeed).Within(kSpeedTolerance));
            Assert.That(Motor.PlanarVelocity.x, Is.EqualTo(0f).Within(kSpeedTolerance));
        }

        /*----------------------------------------------------------------------------------------------------
        | --- WalkingInTheAir_UsesTheWalkSpeed: With walking toggled on, the air speed is the walk speed --- |
        ----------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("With walking toggled on, moving in the air uses the walk speed, as on the ground.")]
        public IEnumerator WalkingInTheAir_UsesTheWalkSpeed()
        {
            yield return BuildOnGround(facing: 0f);
            yield return ToggleWalking();
            yield return TapSpace();
            Press(m_keyboard.wKey);
            yield return Frames(3);

            Assert.That(Motor.IsAirborne, Is.True, "fixture: in the air");
            Assert.That(Motor.PlanarVelocity.z, Is.EqualTo(kWalkSpeed).Within(kSpeedTolerance));
        }

        /*--------------------------------------------------------------------------------------------------------------------------------------
        | --- LandingWhileHoldingW_KeepsTheForwardSpeed: Landing with W held never slows the Player, before, on or after the landing frame --- |
        --------------------------------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Jumping and landing with W held keeps the forward speed on every frame, including the landing frame and after it.")]
        public IEnumerator LandingWhileHoldingW_KeepsTheForwardSpeed()
        {
            yield return BuildOnGround(facing: 0f);
            Press(m_keyboard.wKey);
            yield return Frames(3);
            yield return TapSpace();

            bool landed = false, wasAirborne = false;
            float slowest = float.MaxValue;
            for (int i = 0; i < Seconds(1.2f); ++i)
            {
                yield return null;
                wasAirborne |= Motor.IsAirborne;
                landed |= wasAirborne && !Motor.IsAirborne;
                slowest = Mathf.Min(slowest, Motor.PlanarVelocity.z);
            }

            Assert.That(landed, Is.True, "fixture: jumped and landed");
            Assert.That(slowest, Is.EqualTo(kForwardSpeed).Within(kSpeedTolerance), "never slowed");
        }

        /*--------------------------------------------------------------------------------------------------------------------------
        | --- LandingStandingStill_ThenW_ReachesFullSpeedAtOnce: After a standing landing, W reaches the forward speed at once --- |
        --------------------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("After landing from a standing jump, pressing W reaches the full forward speed at once: landing never locks control.")]
        public IEnumerator LandingStandingStill_ThenW_ReachesFullSpeedAtOnce()
        {
            yield return BuildOnGround(facing: 0f);
            yield return TapSpace();
            for (int guard = 0; Motor.IsAirborne; ++guard)
            {
                Assert.That(guard, Is.LessThan(120), "fixture: never landed");
                yield return null;
            }

            Press(m_keyboard.wKey);
            yield return Frames(2);

            Assert.That(Motor.PlanarVelocity.z, Is.EqualTo(kForwardSpeed).Within(kSpeedTolerance));
        }

        /*---------------------------------------------------------------------------------------
        | --- TurningInTheAir_ChangesTheTravelDirection: Q/E in the air steer a moving jump --- |
        ---------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Turning with E in the air turns the Player, and with W held it travels along its new facing.")]
        public IEnumerator TurningInTheAir_ChangesTheTravelDirection()
        {
            yield return BuildOnGround(facing: 0f);
            yield return TapSpace();
            Press(m_keyboard.wKey);
            Press(m_keyboard.eKey);
            yield return Frames(12);

            Assert.That(Motor.IsAirborne, Is.True, "fixture: still in the air");
            Assert.That(Mathf.DeltaAngle(0f, Motor.Facing), Is.GreaterThan(10f), "turned right");
            Assert.That(Vector3.Angle(Motor.PlanarVelocity, Motor.transform.forward), Is.LessThan(1f), "travels along the new facing");
        }


        /*-----------------
        | --- Falling --- |
        -----------------*/
        /*------------------------------------------------------------------------------------------------------
        | --- WalkingOffAnEdge_FallsAfterTheFallDelay: Falling only counts once airborne longer than 0.2 s --- |
        ------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Running off an edge without jumping: the Player is airborne at once but only counts as falling (for the Fall clip) after the fall delay.")]
        public IEnumerator WalkingOffAnEdge_FallsAfterTheFallDelay()
        {
            yield return BuildOnLedge(kHighLedge);

            yield return RunOffTheEdge();
            bool fallingAtFirst = Motor.IsFalling;
            yield return Frames(Seconds(kFallDelay) + 3);
            bool fallingLater = Motor.IsFalling;

            Assert.That(Motor.IsAirborne, Is.True, "fixture: still in the air");
            Assert.That(fallingAtFirst, Is.False, "not falling yet");
            Assert.That(fallingLater, Is.True, "falling after the delay");
        }

        /*-----------------------------------------------------------------------------------------
        | --- SteppingOffACurb_NeverCountsAsFalling: A small drop lands before the fall delay --- |
        -----------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Running off a curb (0.15 m) never counts as falling: the Player lands before the fall delay, so the Fall clip never plays.")]
        public IEnumerator SteppingOffACurb_NeverCountsAsFalling()
        {
            yield return BuildOnLedge(ledgeHeight: 0.15f);

            bool everFalling = false;
            Press(m_keyboard.wKey);
            for (int i = 0; i < Seconds(0.6f); ++i)
            {
                yield return null;
                everFalling |= Motor.IsFalling;
            }

            Assert.That(Motor.transform.position.z, Is.GreaterThan(0.5f), "fixture: ran off the curb");
            Assert.That(everFalling, Is.False);
        }
    }
}