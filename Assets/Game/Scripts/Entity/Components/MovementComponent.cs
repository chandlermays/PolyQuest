/*---------------------------
| File: MovementComponent.cs
| Author: Chandler Mays
----------------------------*/
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.AI;
//---------------------------------
using PolyQuest.Core;
using PolyQuest.Saving;

namespace PolyQuest.Components
{
    /* ---------------------------------------------------------------------------------------------
     * Role: Handles navigation and movement logic for an entity using Unity's NavMesh system.      *
     *                                                                                              *
     * Responsibilities:                                                                            *
     *      - Controls movement, stopping, and rotation of the entity.                              *
     *      - Integrates with combat and health components to manage movement restrictions.         *
     *      - Calculates valid navigation paths and enforces path length limits.                    *
     *      - Updates animation parameters based on movement state.                                 *
     *      - Supports saving and restoring the entity's position for persistence.                  *
     * ------------------------------------------------------------------------------------------- */
    [RequireComponent(typeof(NavMeshAgent))]
    public class MovementComponent : EntityComponent, ISaveable, IAction
    {
        private enum MovementMode
        {
            kNone,
            kClickToMove,
            kWASD
        }

        [Range(0, 1)]
        [SerializeField] private float m_walkSpeedFraction = 0.5f;
        private bool m_isWalking = false;
        private MovementMode m_movementMode = MovementMode.kNone;
        private float m_baseSpeed;
        private float m_maxPathLength = 20f;

        private NavMeshAgent m_navMeshAgent;
        private CombatComponent m_combatComponent;
        private HealthComponent m_healthComponent;
        private ActionManager m_actionManager;

        private static readonly int kSpeed = Animator.StringToHash("Speed");
        private static readonly int kMoveX = Animator.StringToHash("MoveX");
        private static readonly int kMoveY = Animator.StringToHash("MoveY");
        private static readonly int kIsWalking = Animator.StringToHash("IsWalking");

        private bool IsAlive() => m_healthComponent == null || !m_healthComponent.IsDead;
        public bool IsWASDMoving => m_movementMode == MovementMode.kWASD;
        public bool IsWalking => m_isWalking;

        /*----------------------------------------------------------------
        | --- Awake: Called when the script instance is being loaded --- |
        ----------------------------------------------------------------*/
        protected override void Awake()
        {
            base.Awake();
            m_navMeshAgent = GetComponent<NavMeshAgent>();

            m_combatComponent = GetComponent<CombatComponent>();
            Utilities.CheckForNull(m_combatComponent, nameof(CombatComponent));

            m_healthComponent = GetComponent<HealthComponent>();
            Utilities.CheckForNull(m_healthComponent, nameof(HealthComponent));

            m_actionManager = GetComponent<ActionManager>();
            Utilities.CheckForNull(m_actionManager, nameof(ActionManager));

            m_baseSpeed = m_navMeshAgent.speed;
        }

        /*----------------------------------------- 
        | --- Update: Called upon every frame --- |
        -----------------------------------------*/
        private void Update()
        {
            if (!IsAlive())
            {
                Stop();
                return;
            }
            UpdateAnimator();
        }

        /*----------------------------------------------------------------
        | --- StartMoveAction: The Behavior at the Start of Movement --- |
        ----------------------------------------------------------------*/
        public void StartMoveAction(Vector3 destination)
        {
            if (!IsAlive())
                return;

            m_movementMode = MovementMode.kClickToMove;
            m_actionManager.StartAction(this);
            MoveTo(destination);
        }

        /*---------------------------------------------------------------------
        | --- CanMoveTo: Checks if the Entity can Move to the Destination --- |
        ---------------------------------------------------------------------*/
        public bool CanMoveTo(Vector3 destination)
        {
            NavMeshPath navMeshPath = new();
            if (!NavMesh.CalculatePath(transform.position, destination, NavMesh.AllAreas, navMeshPath))
                return false;

            if (navMeshPath.status != NavMeshPathStatus.PathComplete)
                return false;

            if (GetPathLength(navMeshPath) > m_maxPathLength)
                return false;

            return true;
        }

        /*----------------------------------------------------- 
        | --- MoveTo: Moves the Entity to the Destination --- |
        -----------------------------------------------------*/
        public void MoveTo(Vector3 destination)
        {
            if (!IsAlive())
                return;

            if (!m_navMeshAgent.isOnNavMesh)
            {
                Debug.LogWarning($"Agent {gameObject.name} is not on NavMesh");
                return;
            }

            m_navMeshAgent.destination = destination;
            m_navMeshAgent.isStopped = false;
        }

        /*--------------------------------------------------------- 
        | --- RotateTo: Rotates the Entity to the Destination --- |
        ---------------------------------------------------------*/
        public void RotateTo(Quaternion rotation)
        {
            Transform.rotation = rotation;
        }

        /*--------------------------------------------------- 
        | --- Cancel: Cancel the Movement of the Entity --- |
        ---------------------------------------------------*/
        public void Cancel()
        {
            m_movementMode = MovementMode.kNone;
            Stop();
            m_navMeshAgent.ResetPath();
        }

        /*----------------------------------------------- 
        | --- Stop: Stop the Movement of the Entity --- |
        -----------------------------------------------*/
        public void Stop()
        {
            if (m_navMeshAgent.enabled && m_navMeshAgent.isOnNavMesh)
            {
                m_navMeshAgent.isStopped = true;
            }
        }

        /*--------------------------------------------------------------------------------------------- 
        | --- MoveInDirection: Moves the Entity in the specified world direction (for WASD input) --- |
        ---------------------------------------------------------------------------------------------*/
        public void MoveInDirection(Vector3 worldDirection)
        {
            if (!IsAlive())
                return;

            if (!m_navMeshAgent.isOnNavMesh)
                return;

            m_actionManager.CancelCurrentAction();

            m_movementMode = MovementMode.kWASD;
            m_navMeshAgent.ResetPath();
            m_navMeshAgent.isStopped = false;
            m_navMeshAgent.velocity = worldDirection * m_navMeshAgent.speed;
        }

        /*--------------------------------------------------------- 
        | --- StopWASD: Stops the WASD movement of the Entity --- |
        ---------------------------------------------------------*/
        public void StopWASD()
        {
            if (m_movementMode != MovementMode.kWASD)
                return;

            m_movementMode = MovementMode.kNone;
            m_navMeshAgent.velocity = Vector3.zero;
            Stop();
        }

        /*--------------------------------------------------------------------------- 
        | --- ToggleWalkMode: Toggles between Walk and Run modes for the Entity --- |
        ---------------------------------------------------------------------------*/
        public void ToggleWalkMode()
        {
            SetWalkMode(!m_isWalking);
        }

        /*-------------------------------------------------------------- 
        | --- SetWalkMode: Sets whether the Entity is in Walk Mode --- |
        --------------------------------------------------------------*/
        public void SetWalkMode(bool walk)
        {
            m_isWalking = walk;
            Animator.SetBool(kIsWalking, m_isWalking);
            m_navMeshAgent.speed = m_isWalking ? m_baseSpeed * m_walkSpeedFraction : m_baseSpeed;
        }

        /*-------------------------------------------------------------------------- 
        | --- CaptureState: Capture the current state of the Entity's position --- |
        --------------------------------------------------------------------------*/
        public JToken CaptureState()
        {
            return Transform.position.ToToken();
        }

        /*-------------------------------------------------------------------------- 
        | --- RestoreState: Restore the Entity's position from the saved state --- |
        --------------------------------------------------------------------------*/
        public void RestoreState(JToken state)
        {
            // A position that can't be read is ignored: the Player stays at the spawn point, never the world origin
            if (!state.TryToVector3(out Vector3 position))
                return;

            m_navMeshAgent.enabled = false;
            Transform.position = position;
            m_navMeshAgent.enabled = true;
            m_actionManager.CancelCurrentAction();
        }

        /*------------------------------------------------------------------------------ 
        | --- UpdateAnimator: Updates the Animator with the Entity's current speed --- |
        ------------------------------------------------------------------------------*/
        private void UpdateAnimator()
        {
            Vector3 velocity = m_navMeshAgent.velocity;
            Vector3 localVelocity = Transform.InverseTransformDirection(velocity);

            float speed = localVelocity.magnitude;
            Animator.SetFloat(kSpeed, speed);
            Animator.SetFloat(kMoveX, localVelocity.x);
            Animator.SetFloat(kMoveY, localVelocity.z);
        }

        /*-------------------------------------------------------------------------- 
        | --- GetPathLength: Calculate the length of the path (in Unity Units) --- |
        --------------------------------------------------------------------------*/
        private float GetPathLength(NavMeshPath path)
        {
            float total = 0;

            if (path.corners.Length < 2)
            {
                return total; // No path corners to calculate length
            }

            for (int i = 0; i < path.corners.Length - 1; ++i)
            {
                total += Vector3.Distance(path.corners[i], path.corners[i + 1]);
            }

            return total;
        }
    }
}