/*---------------------------
| File: PlayerDodgeTests.cs
| Author: Chandler Mays
----------------------------*/
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;
//---------------------------------

using PolyQuest.Combat;
using PolyQuest.Core;
using PolyQuest.Input;
using PolyQuest.Player;

namespace PolyQuest.Tests
{
    // Step 5: dodging (V) and endurance on the slice Player, driven from the keyboard through PlayerControls.
    // Frames run at a fixed 60 fps (SliceTestRig), so every timing below is exact.
    public class PlayerDodgeTests : InputTestFixture
    {
        private const float kMaxEndurance = 100f;               // EnduranceComponent's and PlayerMotor's defaults
        private const float kDodgeCost = 50f;
        private const float kRefillRate = 10f;                  // per second, from the moment of the dodge
        private const float kDodgeDistance = 4f;
        private const float kDodgeDuration = 0.75f;
        private const float kClipLength = 1.2f;                 // all four roll clips, trimmed

        private const float kDistanceTolerance = 0.1f;
        private const float kEnduranceTolerance = 0.5f;
        private const int kSettleFrames = 10;
        private const int kFrameTolerance = 1;
        private const float kNoJump = 0.1f;                     // resting height wobble; a jump rises over a metre
        private const float kLedgeTop = 2f;

        private Keyboard m_keyboard;
        private SliceTestRig m_rig;
        private PlayerRig m_playerRig;                          // only the tests that need health build the real prefab
        private GameObject m_extraCamera;
        private GameObject m_attacker;
        private GameObject m_extraGuard;
        private GameObject m_arrow;

        private PlayerMotor Motor => m_rig.Motor;
        private EnduranceComponent Endurance => Motor.GetComponent<EnduranceComponent>();
        private Vector3 Position => Motor.transform.position;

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
            if (m_arrow != null) Object.DestroyImmediate(m_arrow);
            if (m_attacker != null) Object.DestroyImmediate(m_attacker);
            if (m_extraGuard != null) Object.DestroyImmediate(m_extraGuard);
            if (m_extraCamera != null) Object.DestroyImmediate(m_extraCamera);
            m_playerRig?.Dispose();
            m_playerRig = null;
            m_rig.Dispose();                                    // also puts the frame time back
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

        /*------------------------------------------------------------
        | --- Tap: Presses a key for one frame, then releases it --- |
        ------------------------------------------------------------*/
        private IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            Release(key);
        }

        /*----------------------------------------------------------------------------------
        | --- Build: The Player settled on flat ground, driven by this test's controls --- |
        ----------------------------------------------------------------------------------*/
        private IEnumerator Build(float facing = 0f)
        {
            m_rig.Build(facing);
            yield return Frames(kSettleFrames);

            FieldInfo motorField = typeof(PlayerControls).GetField("m_motor", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(motorField?.GetValue(m_rig.Controls), Is.SameAs(Motor), "fixture: the controls drive this test's Player");
            for (int guard = 0; !Motor.IsGrounded; ++guard)    // the controller's ground check can drop for a frame
            {
                Assert.That(guard, Is.LessThan(10), "fixture: never settled on the ground");
                yield return null;
            }
        }

        /*------------------------------------------------------------------------
        | --- SetMotorSetting: Sets one of PlayerMotor's serialized settings --- |
        ------------------------------------------------------------------------*/
        private void SetMotorSetting(string field, object value)
        {
            FieldInfo info = typeof(PlayerMotor).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(info, Is.Not.Null, $"PlayerMotor has no setting '{field}'");
            info.SetValue(Motor, value);
        }

        /*--------------------------------------------------------------------------------------------
        | --- SetField: Sets a private field on any object (for settings a test needs to change) --- |
        --------------------------------------------------------------------------------------------*/
        private static void SetField(object target, string field, object value)
        {
            FieldInfo info = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(info, Is.Not.Null, $"{target.GetType().Name} has no field '{field}'");
            info.SetValue(target, value);
        }

        /*-------------------------------------------------------------------------------------------------------
        | --- Dodge: Holds the given keys, taps V, and waits for the dodge to finish, reporting what it did --- |
        -------------------------------------------------------------------------------------------------------*/
        private IEnumerator Dodge(System.Action<DodgeRecord> report, params ButtonControl[] keys)
        {
            // One key change per frame: two key changes between the same pair of frames aren't reliable in the test harness
            foreach (ButtonControl key in keys)
            {
                Press(key);
                yield return null;
            }
            DodgeRecord record = new DodgeRecord { Start = Position };
            yield return Tap(m_keyboard.vKey);
            record.Started = Motor.IsDodging;                   // on the press frame itself
            Assert.That(record.Started, Is.True,
                $"fixture: the dodge started on the press (IsAirborne {Motor.IsAirborne}, IsGrounded {Motor.IsGrounded}, " +
                $"IsDodging {Motor.IsDodging}, endurance {Endurance.Current})");

            // The direction is locked now; released keys can't add normal movement on the dodge's last frame
            foreach (ButtonControl key in keys)
                Release(key);

            record.Roll = Motor.CurrentDodgeRoll;
            record.Frames = 1;
            for (; Motor.IsDodging; ++record.Frames)
            {
                Assert.That(record.Frames, Is.LessThan(120), "fixture: the dodge never ended");
                yield return null;
            }

            record.End = Position;
            report(record);
        }

        private struct DodgeRecord
        {
            public bool Started;
            public Vector3 Start, End;
            public int Frames;                                  // frames the dodge lasted, counting the press frame
            public DodgeRoll Roll;

            public Vector3 Planar => Vector3.ProjectOnPlane(End - Start, Vector3.up);
        }

        /*---------------------------------------------------------------------------------------------------
        | --- BuildSlicePrefab: The real slice Player (which has health), with the controls on a camera --- |
        ---------------------------------------------------------------------------------------------------*/
        private IEnumerator BuildSlicePrefab()
        {
            // The slice prefab still logs its known null errors (CombatComponent looks for the removed
            // MovementComponent) until the core refactor; they aren't what these tests check
            LogAssert.ignoreFailingMessages = true;
            Time.captureDeltaTime = SliceTestRig.kFrameTime;   // the same fixed 60 fps as the flat-ground tests

            m_playerRig = new PlayerRig(PlayerRig.kSlicePlayerPrefab);
            Assert.That(InputManager.Instance, Is.Not.Null, "fixture: an InputManager reads the keyboard");
            m_extraGuard = new GameObject("InputGuard");        // as in the game (PlayerControls treats none as unlocked)
            m_extraGuard.AddComponent<InputGuard>();
            GameObject player = m_playerRig.Player;
            Assert.That(player.GetComponent<EnduranceComponent>(), Is.Not.Null,
                "fixture: add an EnduranceComponent to New Player (Slice)");
            m_extraCamera = new GameObject("Player Camera");
            m_extraCamera.AddComponent<Unity.Cinemachine.CinemachineCamera>().Target.TrackingTarget = player.transform;
            m_extraCamera.AddComponent<Unity.Cinemachine.CinemachineOrbitalFollow>();
            m_extraCamera.AddComponent<PlayerControls>();
            m_attacker = new GameObject("Attacker");            // no faction: every hit counts
            yield return Frames(kSettleFrames);
        }


        /*-------------------
        | --- Endurance --- |
        -------------------*/
        /*---------------------------------------------------------------------------
        | --- Endurance_StartsFull: The Player starts with 100 of 100 endurance --- |
        ---------------------------------------------------------------------------*/
        [UnityTest]
        [Description("The Player starts with full endurance: 100 of 100, readable for tests and the UI.")]
        public IEnumerator Endurance_StartsFull()
        {
            yield return Build();

            Assert.That(Endurance.Max, Is.EqualTo(kMaxEndurance));
            Assert.That(Endurance.Current, Is.EqualTo(kMaxEndurance));
        }

        /*----------------------------------------------------------------------
        | --- ADodge_Spends50Endurance: V spends half the bar on the press --- |
        ----------------------------------------------------------------------*/
        [UnityTest]
        [Description("A dodge spends 50 endurance the moment it starts.")]
        public IEnumerator ADodge_Spends50Endurance()
        {
            yield return Build();

            yield return Tap(m_keyboard.vKey);

            Assert.That(Motor.IsDodging, Is.True, "fixture: the dodge started");
            Assert.That(Endurance.Current, Is.EqualTo(kMaxEndurance - kDodgeCost).Within(kEnduranceTolerance));
        }

        /*-------------------------------------------------------------------------------------------------------
        | --- TwoDodgesFromFull_ThenVDoesNothing: Back-to-back dodges empty the bar; a third V does nothing --- |
        -------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("From full, two dodges in a row are possible; a third V right after does nothing: no dodge, no movement, no endurance spent.")]
        public IEnumerator TwoDodgesFromFull_ThenVDoesNothing()
        {
            yield return Build();
            DodgeRecord first = default, second = default;

            yield return Dodge(r => first = r);
            yield return Dodge(r => second = r);
            float before = Endurance.Current;
            Vector3 from = Position;
            yield return Tap(m_keyboard.vKey);
            bool thirdStarted = Motor.IsDodging;
            yield return Frames(10);

            Assert.That(first.Started && second.Started, Is.True, "two dodges from full");
            Assert.That(before, Is.LessThan(kDodgeCost), "fixture: not enough left for a third");
            Assert.That(thirdStarted, Is.False, "no third dodge");
            Assert.That(Vector3.Distance(Position, from), Is.LessThan(0.01f), "didn't move");
            Assert.That(Endurance.Current, Is.GreaterThanOrEqualTo(before), "nothing spent");
        }

        /*------------------------------------------------------------------------------------------------------
        | --- Endurance_Refills10PerSecond_FromTheDodge_UpToMax: Refilling starts at once and stops at 100 --- |
        ------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Endurance refills at 10 per second starting immediately (no delay after a dodge) and stops at the maximum.")]
        public IEnumerator Endurance_Refills10PerSecond_FromTheDodge_UpToMax()
        {
            yield return Build();

            yield return Tap(m_keyboard.vKey);                  // one frame after the press
            yield return Frames(Seconds(1f) - 1);               // one second after the press
            float afterOneSecond = Endurance.Current;
            yield return Frames(Seconds(5f));
            float afterSix = Endurance.Current;

            Assert.That(afterOneSecond, Is.EqualTo(kMaxEndurance - kDodgeCost + kRefillRate).Within(kEnduranceTolerance));
            Assert.That(afterSix, Is.EqualTo(kMaxEndurance), "stops exactly at the maximum");
        }


        /*-------------------
        | --- The Dodge --- |
        -------------------*/
        /*--------------------------------------------------------------------------------------------------
        | --- V_DodgesFourMetres_InThreeQuartersOfASecond: W+V covers 4 m along the facing over 0.75 s --- |
        --------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("A dodge moves about 4 m at a fixed speed over 0.75 s, then ends; with no keys held afterwards the Player stands still.")]
        public IEnumerator V_DodgesFourMetres_InThreeQuartersOfASecond()
        {
            yield return Build(facing: 0f);
            DodgeRecord dodge = default;

            yield return Dodge(r => dodge = r, m_keyboard.wKey);
            Vector3 stoppedAt = Position;
            yield return Frames(5);

            Assert.That(dodge.Planar.z, Is.EqualTo(kDodgeDistance).Within(kDistanceTolerance), "4 m forward");
            Assert.That(dodge.Planar.x, Is.EqualTo(0f).Within(kDistanceTolerance));
            Assert.That(dodge.Frames, Is.EqualTo(Seconds(kDodgeDuration)).Within(kFrameTolerance), "0.75 s");
            Assert.That(Vector3.Distance(Position, stoppedAt), Is.LessThan(0.01f), "stands still after");
        }

        // One case per direction: the keys held, the direction they mean (x strafe, y forward) and the roll it plays
        public struct DirectionCase
        {
            public string Name;
            public Key[] Keys;
            public Vector2 Local;
            public DodgeRoll Roll;

            public DirectionCase(string name, Vector2 local, DodgeRoll roll, params Key[] keys)
            {
                Name = name;
                Keys = keys;
                Local = local;
                Roll = roll;
            }

            public override string ToString() => Name;
        }

        private static readonly DirectionCase[] kDirectionCases =
        {
            new DirectionCase("W",   new Vector2(0f, 1f),   DodgeRoll.Forward,  Key.W),
            new DirectionCase("S",   new Vector2(0f, -1f),  DodgeRoll.Backward, Key.S),
            new DirectionCase("A",   new Vector2(-1f, 0f),  DodgeRoll.Left,     Key.A),
            new DirectionCase("D",   new Vector2(1f, 0f),   DodgeRoll.Right,    Key.D),
            new DirectionCase("W+A", new Vector2(-1f, 1f),  DodgeRoll.Forward,  Key.W, Key.A),
            new DirectionCase("W+D", new Vector2(1f, 1f),   DodgeRoll.Forward,  Key.W, Key.D),
            new DirectionCase("S+A", new Vector2(-1f, -1f), DodgeRoll.Backward, Key.S, Key.A),
            new DirectionCase("S+D", new Vector2(1f, -1f),  DodgeRoll.Backward, Key.S, Key.D),
        };

        /*---------------------------------------------------------------------------------------------------------------------
        | --- EightDirections_FromTheHeldKeys_RelativeToTheFacing: Each key combination dodges its way and plays its roll --- |
        ---------------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("The held movement keys pick one of 8 directions relative to the character's facing. Straight directions play their own roll; diagonals travel at 45 degrees playing the forward or backward roll, with the character still facing forward.")]
        public IEnumerator EightDirections_FromTheHeldKeys_RelativeToTheFacing([ValueSource(nameof(kDirectionCases))] DirectionCase c)
        {
            const float kFacing = 90f;                          // facing +x, so the directions can't be mistaken for world axes
            yield return Build(kFacing);
            ButtonControl[] keys = System.Array.ConvertAll(c.Keys, key => (ButtonControl)m_keyboard[key]);
            DodgeRecord dodge = default;

            yield return Dodge(r => dodge = r, keys);

            Vector3 expected = Quaternion.Euler(0f, kFacing, 0f) * new Vector3(c.Local.x, 0f, c.Local.y).normalized * kDodgeDistance;
            Assert.That(Vector3.Distance(dodge.Planar, expected), Is.LessThan(kDistanceTolerance),
                $"{c.Name}: moved {dodge.Planar}, expected {expected}");
            Assert.That(dodge.Roll, Is.EqualTo(c.Roll), $"{c.Name}: roll");
            Assert.That(Mathf.DeltaAngle(kFacing, Motor.Facing), Is.EqualTo(0f).Within(0.5f), $"{c.Name}: still facing forward");
        }

        /*-------------------------------------------------------------------------------
        | --- NoKeyHeld_DodgesBackward: V alone rolls straight back from the facing --- |
        -------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("With no movement key held, V dodges straight backward from the character's facing, playing the backward roll.")]
        public IEnumerator NoKeyHeld_DodgesBackward()
        {
            yield return Build(facing: 0f);
            DodgeRecord dodge = default;

            yield return Dodge(r => dodge = r);

            Assert.That(dodge.Planar.z, Is.EqualTo(-kDodgeDistance).Within(kDistanceTolerance));
            Assert.That(dodge.Planar.x, Is.EqualTo(0f).Within(kDistanceTolerance));
            Assert.That(dodge.Roll, Is.EqualTo(DodgeRoll.Backward));
        }

        /*----------------------------------------------------------------------------------------------
        | --- MovementKeysDuringADodge_AreIgnored: Keys pressed mid-dodge don't bend or stretch it --- |
        ----------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Movement keys pressed during a dodge are ignored: the dodge keeps its direction and length.")]
        public IEnumerator MovementKeysDuringADodge_AreIgnored()
        {
            yield return Build(facing: 0f);
            Press(m_keyboard.wKey);
            yield return null;                                  // one key change per frame
            Vector3 start = Position;
            yield return Tap(m_keyboard.vKey);
            Release(m_keyboard.wKey);
            yield return Frames(10);
            Press(m_keyboard.dKey);
            Press(m_keyboard.sKey);
            for (int guard = 0; Motor.IsDodging; ++guard)
            {
                Assert.That(guard, Is.LessThan(120), "fixture: the dodge never ended");
                yield return null;
            }
            Vector3 moved = Vector3.ProjectOnPlane(Position - start, Vector3.up);

            Assert.That(moved.z, Is.EqualTo(kDodgeDistance).Within(kDistanceTolerance), "kept going forward");
            Assert.That(moved.x, Is.EqualTo(0f).Within(kDistanceTolerance), "D didn't bend it");
        }

        /*-----------------------------------------------------------------------------------------------------
        | --- TurningDuringADodge_DoesNotSteerIt: Q/E mid-dodge turn the facing but leave the path locked --- |
        -----------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("The dodge's direction is locked when it starts: Q/E during it still turn the character's facing, but never steer the dodge.")]
        public IEnumerator TurningDuringADodge_DoesNotSteerIt()
        {
            yield return Build(facing: 0f);
            Press(m_keyboard.wKey);
            yield return null;                                  // one key change per frame
            Vector3 start = Position;
            yield return Tap(m_keyboard.vKey);
            Release(m_keyboard.wKey);
            Press(m_keyboard.eKey);
            for (int guard = 0; Motor.IsDodging; ++guard)
            {
                Assert.That(guard, Is.LessThan(120), "fixture: the dodge never ended");
                yield return null;
            }
            Release(m_keyboard.eKey);
            Vector3 moved = Vector3.ProjectOnPlane(Position - start, Vector3.up);

            Assert.That(moved.z, Is.EqualTo(kDodgeDistance).Within(kDistanceTolerance), "straight along the starting direction");
            Assert.That(moved.x, Is.EqualTo(0f).Within(kDistanceTolerance), "not steered");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f, Motor.Facing)), Is.GreaterThan(45f), "but the facing still turned");
        }

        /*---------------------------------------------------------------------------------------
        | --- SpaceDuringADodge_DoesNotJump: Space can't jump out of a dodge, then or after --- |
        ---------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Space during a dodge doesn't jump, neither during the dodge nor when it ends.")]
        public IEnumerator SpaceDuringADodge_DoesNotJump()
        {
            yield return Build();
            float ground = Position.y;

            yield return Tap(m_keyboard.vKey);
            yield return Frames(10);
            yield return Tap(m_keyboard.spaceKey);
            float peak = ground;
            for (int i = 0; i < Seconds(1f); ++i)
            {
                yield return null;
                peak = Mathf.Max(peak, Position.y);
            }

            Assert.That(peak - ground, Is.LessThan(kNoJump));
        }

        /*-------------------------------------------------------------------------------------
        | --- VDuringADodge_NeitherCancelsNorQueues: A second V mid-dodge changes nothing --- |
        -------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("V during a dodge neither cancels it nor queues another: the dodge runs its full length, no more endurance is spent, and no second dodge follows.")]
        public IEnumerator VDuringADodge_NeitherCancelsNorQueues()
        {
            yield return Build(facing: 0f);
            Vector3 start = Position;

            yield return Tap(m_keyboard.vKey);
            yield return Frames(10);
            yield return Tap(m_keyboard.vKey);
            float afterSecondPress = Endurance.Current;
            int frames = 12;
            for (; Motor.IsDodging; ++frames)
            {
                Assert.That(frames, Is.LessThan(120), "fixture: the dodge never ended");
                yield return null;
            }
            yield return Frames(30);
            bool dodgingAgain = Motor.IsDodging;
            Vector3 moved = Vector3.ProjectOnPlane(Position - start, Vector3.up);

            Assert.That(afterSecondPress, Is.GreaterThan(kMaxEndurance - kDodgeCost - kEnduranceTolerance), "only one dodge paid for");
            Assert.That(frames, Is.EqualTo(Seconds(kDodgeDuration)).Within(kFrameTolerance), "ran its full length");
            Assert.That(dodgingAgain, Is.False, "no queued dodge");
            Assert.That(moved.magnitude, Is.EqualTo(kDodgeDistance).Within(kDistanceTolerance), "one dodge's distance");
        }

        /*------------------------------------------------------------------------------------
        | --- WalkMode_DodgesTheSameAsRunning: Walking doesn't shorten or slow the dodge --- |
        ------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("With walking toggled on, the dodge is the same as when running: same distance, same length.")]
        public IEnumerator WalkMode_DodgesTheSameAsRunning()
        {
            yield return Build(facing: 0f);
            yield return Tap(m_keyboard.numpadMinusKey);
            yield return null;
            DodgeRecord dodge = default;

            yield return Dodge(r => dodge = r, m_keyboard.wKey);

            Assert.That(Motor.IsWalking, Is.True, "fixture: walking");
            Assert.That(dodge.Planar.z, Is.EqualTo(kDodgeDistance).Within(kDistanceTolerance));
            Assert.That(dodge.Frames, Is.EqualTo(Seconds(kDodgeDuration)).Within(kFrameTolerance));
        }

        /*---------------------------------------------------------------------
        | --- Airborne_VDoesNothing: A dodge can only start on the ground --- |
        ---------------------------------------------------------------------*/
        [UnityTest]
        [Description("V does nothing while airborne: no dodge and no endurance spent.")]
        public IEnumerator Airborne_VDoesNothing()
        {
            yield return Build();

            yield return Tap(m_keyboard.spaceKey);
            yield return Frames(3);
            Assert.That(Motor.IsAirborne, Is.True, "fixture: in the air");
            yield return Tap(m_keyboard.vKey);

            Assert.That(Motor.IsDodging, Is.False);
            Assert.That(Endurance.Current, Is.EqualTo(kMaxEndurance));
        }

        /*-------------------------------------------------------------------------------------------------------------------------
        | --- RollingOffALedge_FinishesTheDodge_WhileFalling: Off an edge, gravity applies but the dodge runs its full length --- |
        -------------------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Rolling off a ledge: gravity applies as soon as the Player leaves the ground, but the dodge keeps its speed, direction, length and invulnerability, and the Player lands wherever that takes it.")]
        public IEnumerator RollingOffALedge_FinishesTheDodge_WhileFalling()
        {
            yield return Build(facing: 0f);
            m_rig.Box("Ledge", new Vector3(0f, kLedgeTop * 0.5f, -5f), new Vector3(4f, kLedgeTop, 10f));   // edge at z = 0
            Motor.Teleport(new Vector3(0f, kLedgeTop + 0.05f, -0.5f), 0f);
            yield return Frames(kSettleFrames);
            float top = Position.y;
            DodgeRecord dodge = default;
            bool fellWhileDodging = false, evadedInTheAir = true;

            IEnumerator run = Dodge(r => dodge = r, m_keyboard.wKey);
            while (run.MoveNext())
            {
                yield return run.Current;
                if (Motor.IsDodging && Motor.IsAirborne)
                {
                    fellWhileDodging |= Position.y < top - 0.3f;
                    evadedInTheAir &= Motor.IsEvading;
                }
            }
            yield return Frames(Seconds(1f));

            Assert.That(fellWhileDodging, Is.True, "gravity applied during the dodge");
            Assert.That(evadedInTheAir, Is.True, "still invulnerable in the air");
            Assert.That(dodge.Frames, Is.EqualTo(Seconds(kDodgeDuration)).Within(kFrameTolerance), "full length");
            Assert.That(dodge.Planar.z, Is.EqualTo(kDodgeDistance).Within(kDistanceTolerance), "full distance, locked direction");
            Assert.That(Motor.IsGrounded, Is.True, "landed below");
            Assert.That(Position.y, Is.LessThan(0.2f));
        }

        /*--------------------------------------------------------------------------------------------------
        | --- VWellAfterLeavingALedge_DoesNothing: The ground grace is a few frames, not a ledge dodge --- |
        --------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("V pressed well after running off a ledge (0.2 s) does nothing: the ground grace only covers the ground check's one-frame dropouts, it isn't a way to dodge off ledges.")]
        public IEnumerator VWellAfterLeavingALedge_DoesNothing()
        {
            yield return Build(facing: 0f);
            m_rig.Box("Ledge", new Vector3(0f, kLedgeTop * 0.5f, -5f), new Vector3(4f, kLedgeTop, 10f));   // edge at z = 0
            Motor.Teleport(new Vector3(0f, kLedgeTop + 0.05f, -0.5f), 0f);
            yield return Frames(kSettleFrames);

            Press(m_keyboard.wKey);
            for (int guard = 0; Motor.IsGrounded; ++guard)
            {
                Assert.That(guard, Is.LessThan(120), "fixture: never ran off the ledge");
                yield return null;
            }
            yield return Frames(Seconds(0.2f) - 1);
            Release(m_keyboard.wKey);
            yield return null;                                  // one key change per frame
            Assert.That(Motor.IsAirborne, Is.True, "fixture: still falling");
            yield return Tap(m_keyboard.vKey);

            Assert.That(Motor.IsDodging, Is.False);
            Assert.That(Endurance.Current, Is.EqualTo(kMaxEndurance));
        }

        /*---------------------------------------------------------------------------
        | --- WhileInputIsLocked_VDoesNothing: No dodging while input is locked --- |
        ---------------------------------------------------------------------------*/
        [UnityTest]
        [Description("While input is locked (e.g. during a conversation), V doesn't dodge.")]
        public IEnumerator WhileInputIsLocked_VDoesNothing()
        {
            yield return Build();
            m_rig.Guard.LockInput();

            yield return Tap(m_keyboard.vKey);

            Assert.That(Motor.IsDodging, Is.False);
            Assert.That(Endurance.Current, Is.EqualTo(kMaxEndurance));
        }

        /*---------------------------------------------------------------------------
        | --- ADeadPlayer_CannotDodge: Once the Player has died, V does nothing --- |
        ---------------------------------------------------------------------------*/
        [UnityTest]
        [Description("Once the Player has died, V doesn't dodge. Uses the real slice Player prefab, which has health.")]
        public IEnumerator ADeadPlayer_CannotDodge()
        {
            yield return BuildSlicePrefab();
            PlayerMotor motor = m_playerRig.Player.GetComponent<PlayerMotor>();

            // Control: the same prefab dodges while alive, so the check below can't pass for want of input
            yield return Tap(m_keyboard.vKey);
            Assert.That(motor.IsDodging, Is.True, "fixture: the live Player dodges");
            for (int guard = 0; motor.IsDodging; ++guard)
            {
                Assert.That(guard, Is.LessThan(120), "fixture: the dodge never ended");
                yield return null;
            }
            motor.GetComponent<EnduranceComponent>().Refill();
            yield return Frames(5);

            m_playerRig.Health.TakeDamage(m_attacker, 1_000_000f);
            yield return null;
            Assert.That(m_playerRig.Health.IsDead, Is.True, "fixture: the Player died");
            Vector3 from = motor.transform.position;
            yield return Tap(m_keyboard.vKey);
            yield return Frames(10);

            Assert.That(motor.IsDodging, Is.False);
            Assert.That(Vector3.Distance(motor.transform.position, from), Is.LessThan(0.05f));
        }


        /*-------------------------
        | --- Invulnerability --- |
        -------------------------*/
        /*------------------------------------------------------------------------------------------------------
        | --- TheWholeDodge_EvadesDamage: Hits during the dodge land but deal nothing; after it, they hurt --- |
        ------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("For the whole dodge, every hit still lands but deals zero damage: health doesn't change and the hit is reported as evaded (for the later Evade feedback), not as a hit. Once the dodge ends, hits deal damage again.")]
        public IEnumerator TheWholeDodge_EvadesDamage()
        {
            yield return BuildSlicePrefab();
            PlayerMotor motor = m_playerRig.Player.GetComponent<PlayerMotor>();
            var health = m_playerRig.Health;
            int evaded = 0, hits = 0;
            GameObject evadedFrom = null;
            health.OnEvaded += instigator => { ++evaded; evadedFrom = instigator; };
            health.OnHit += _ => ++hits;
            float full = health.CurrentHealth;

            yield return Tap(m_keyboard.vKey);
            Assert.That(motor.IsDodging, Is.True, "fixture: dodging");
            health.TakeDamage(m_attacker, 10f);                 // at the start
            yield return Frames(Seconds(kDodgeDuration) - 4);
            Assert.That(motor.IsDodging, Is.True, "fixture: still dodging near the end");
            health.TakeDamage(m_attacker, 10f);                 // near the end
            float duringDodge = health.CurrentHealth;
            int evadedDuring = evaded, hitsDuring = hits;

            for (int guard = 0; motor.IsDodging; ++guard)
            {
                Assert.That(guard, Is.LessThan(120), "fixture: the dodge never ended");
                yield return null;
            }
            health.TakeDamage(m_attacker, 10f);                 // after it

            Assert.That(duringDodge, Is.EqualTo(full), "no damage during the dodge");
            Assert.That(evadedDuring, Is.EqualTo(2), "both hits reported as evaded");
            Assert.That(evadedFrom, Is.SameAs(m_attacker), "evaded hits name the attacker");
            Assert.That(hitsDuring, Is.EqualTo(0), "evaded hits aren't reported as hits");
            Assert.That(health.CurrentHealth, Is.EqualTo(full - 10f).Within(0.001f), "hurts again after the dodge");
            Assert.That(hits, Is.EqualTo(1));
        }


        /*-------------------------------------------------------------------------------------------------------------
        | --- AnArrowHittingADodgingPlayer_IsUsedUp_AndEvaded: The arrow collides and is spent, but deals nothing --- |
        -------------------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("An arrow that reaches a dodging Player still collides and is used up, but deals no damage and is reported as evaded.")]
        public IEnumerator AnArrowHittingADodgingPlayer_IsUsedUp_AndEvaded()
        {
            yield return BuildSlicePrefab();
            GameObject player = m_playerRig.Player;
            PlayerMotor motor = player.GetComponent<PlayerMotor>();
            var health = m_playerRig.Health;
            int evaded = 0, hits = 0;
            health.OnEvaded += _ => ++evaded;
            health.OnHit += _ => ++hits;
            float full = health.CurrentHealth;

            // A fast homing arrow, fired from 3 m in front, so it lands early in the dodge
            m_arrow = new GameObject("Arrow");
            m_arrow.transform.position = player.transform.position + player.transform.forward * 3f + Vector3.up;
            SphereCollider trigger = m_arrow.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.2f;
            m_arrow.AddComponent<Rigidbody>().isKinematic = true;
            Projectile arrow = m_arrow.AddComponent<Projectile>();
            SetField(arrow, "m_speed", 30f);
            SetField(arrow, "m_isHoming", true);

            yield return Tap(m_keyboard.vKey);
            Assert.That(motor.IsDodging, Is.True, "fixture: dodging");
            arrow.SetTarget(player.transform, m_attacker, 10f);
            bool dodgingWhenSpent = false;
            for (int guard = 0; m_arrow != null; ++guard)
            {
                Assert.That(guard, Is.LessThan(Seconds(1f)), "the arrow never hit");
                dodgingWhenSpent = motor.IsDodging;
                yield return null;
            }

            Assert.That(dodgingWhenSpent, Is.True, "fixture: it hit during the dodge");
            Assert.That(health.CurrentHealth, Is.EqualTo(full), "no damage");
            Assert.That(evaded, Is.EqualTo(1), "reported as evaded");
            Assert.That(hits, Is.EqualTo(0), "not reported as a hit");
        }


        /*-------------------
        | --- Animation --- |
        -------------------*/
        /*----------------------------------------------------------------------------------------------------
        | --- ThePlaybackSpeed_FinishesTheClipWithTheDodge: The roll plays at clip length / dodge length --- |
        ----------------------------------------------------------------------------------------------------*/
        [UnityTest]
        [Description("The roll clip plays at (clip length / dodge length) so it finishes exactly when the dodge does: 1.6x by default, and it follows a change to the dodge length.")]
        public IEnumerator ThePlaybackSpeed_FinishesTheClipWithTheDodge()
        {
            yield return Build();

            yield return Tap(m_keyboard.vKey);
            float byDefault = Motor.DodgePlaybackSpeed;
            for (int guard = 0; Motor.IsDodging; ++guard)
            {
                Assert.That(guard, Is.LessThan(120), "fixture: the dodge never ended");
                yield return null;
            }
            SetMotorSetting("m_dodgeDuration", 1f);
            Endurance.Refill();
            yield return Tap(m_keyboard.vKey);
            float longerDodge = Motor.DodgePlaybackSpeed;

            Assert.That(byDefault, Is.EqualTo(kClipLength / kDodgeDuration).Within(0.001f), "1.6x");
            Assert.That(longerDodge, Is.EqualTo(kClipLength / 1f).Within(0.001f), "follows the dodge length");
        }
    }
}