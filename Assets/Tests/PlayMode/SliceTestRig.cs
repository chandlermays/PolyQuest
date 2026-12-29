/*---------------------------
| File: SliceTestRig.cs
| Author: Chandler Mays
----------------------------*/
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
//---------------------------------
using PolyQuest.Core;
using PolyQuest.Input;
using PolyQuest.Player;

namespace PolyQuest.Tests
{
    // Builds the Milestone 2 slice Player for PlayMode tests: flat ground, an InputManager and InputGuard (build after
    // the InputTestFixture adds its devices), a Player on a CharacterController + PlayerMotor standing on the ground, and
    // the Player Camera with the PlayerControls that drive it.
    // Frames run at a fixed 60 fps while the rig exists, so movement is the same on every machine.
    internal sealed class SliceTestRig
    {
        public const float kFrameTime = 1f / 60f;

        private readonly List<GameObject> m_created = new();

        public PlayerMotor Motor { get; private set; }
        public PlayerControls Controls { get; private set; }
        public InputGuard Guard { get; private set; }

        /*---------------------------------------------------------------------------
        | --- Build: Flat ground, input, and the Player standing on it at a yaw --- |
        ---------------------------------------------------------------------------*/
        public SliceTestRig Build(float facing = 0f)
        {
            Time.captureDeltaTime = kFrameTime;

            Box("Ground", new Vector3(0f, -0.5f, 0f), new Vector3(200f, 1f, 200f));      // top surface at y = 0

            Track(new GameObject("InputManager")).AddComponent<InputManager>();
            Guard = Track(new GameObject("InputGuard")).AddComponent<InputGuard>();

            GameObject player = Track(new GameObject("Player") { tag = "Player" });
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 0f), Quaternion.Euler(0f, facing, 0f));
            CharacterController controller = player.AddComponent<CharacterController>();
            controller.height = 2f;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, 1f, 0f);
            Motor = player.AddComponent<PlayerMotor>();

            // The Player Camera carries the controls that drive the motor
            GameObject camera = Track(new GameObject("Player Camera"));
            camera.AddComponent<CinemachineCamera>().Target.TrackingTarget = Motor.transform;
            camera.AddComponent<CinemachineOrbitalFollow>();
            Controls = camera.AddComponent<PlayerControls>();
            return this;
        }

        /*-------------------------------------------------------------------------------
        | --- Box: A static box collider, centred and sized in world space (ledges) --- |
        -------------------------------------------------------------------------------*/
        public GameObject Box(string name, Vector3 centre, Vector3 size)
        {
            GameObject box = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            box.name = name;
            box.transform.position = centre;
            box.transform.localScale = size;
            return box;
        }

        /*------------------------------------------------------------
        | --- AddZoom: Adds the zoom script to the Player Camera --- |
        ------------------------------------------------------------*/
        public PlayerCameraZoom AddZoom()
        {
            return Controls.gameObject.AddComponent<PlayerCameraZoom>();
        }

        /*----------------------------------------------------------------------
        | --- Track: Registers an object for the rig to destroy on Dispose --- |
        ----------------------------------------------------------------------*/
        public GameObject Track(GameObject gameObject)
        {
            m_created.Add(gameObject);
            return gameObject;
        }

        /*------------------------------------------------------------------------------
        | --- Dispose: Destroys everything the rig created and restores frame time --- |
        ------------------------------------------------------------------------------*/
        public void Dispose()
        {
            Time.captureDeltaTime = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            foreach (GameObject gameObject in m_created)
            {
                if (gameObject != null)
                    Object.DestroyImmediate(gameObject);
            }
            m_created.Clear();
        }
    }
}