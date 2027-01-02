/*---------------------------
| File: HealthComponent.cs
| Author: Chandler Mays
----------------------------*/
using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
//---------------------------------
using PolyQuest.Attributes;
using PolyQuest.Saving;

namespace PolyQuest.Components
{
    /* ---------------------------------------------------------------------------------------------
     * Role: Manages health, damage, and death logic for an entity.                                *
     *                                                                                             *
     * Responsibilities:                                                                           *
     *      - Tracks current health and death state.                                               *
     *      - Handles taking damage, triggering death, and replenishing health.                    *
     *      - Raises events for health changes and hits.                                           *
     *      - While an IEvasion on the entity is evading (a dodge), hits land but deal no damage,  *
     *        raising OnEvaded instead of OnHit (so they don't count toward combat).               *
     *      - Grants experience to the instigator on death.                                        *
     *      - Supports saving and restoring health state.                                          *
     * ------------------------------------------------------------------------------------------- */
    public class HealthComponent : EntityComponent, ISaveable, IRestoreCompleted
    {
        [Header("Health Settings")]
        [SerializeField] private float m_health;

        private bool m_isDead = false;
        public event Action OnHealthChanged;        // Event for when the Health changes
        public event Action<GameObject> OnHit;      // Event for when the Entity is hit
        public event Action<GameObject> OnEvaded;   // Event for when a hit lands while evading (no damage)
        public event Action OnDeath;                // Event for when the Entity dies

        public float CurrentHealth => m_health;     // Returns the Current Health
        public bool IsDead => m_isDead;             // Returns if the Entity is Dead

        [System.Serializable]
        private struct HealthSaveData
        {
            public float health;
            public bool isDead;
        }

        private bool m_hasBeenInitialized = false;
        private float m_lastKnownMaxHealth = 0f;
        private float? m_restoredHealth = null;     // The saved health, put back exactly once the whole load is done

        /* --- Components --- */
        private BaseStats m_stats;
        private Experience m_experienceComponent;
        private CapsuleCollider m_capsuleCollider;

        /* --- Animation Parameter --- */
        private const string kDeath = "Death";

        public event Action OnCombatEntered;
        public event Action OnCombatExited;

        public void NotifyCombatEntered() => OnCombatEntered?.Invoke();
        public void NotifyCombatExited() => OnCombatExited?.Invoke();

        /*----------------------------------------------------------------
        | --- Awake: Called when the script instance is being loaded --- |
        ----------------------------------------------------------------*/
        protected override void Awake()
        {
            base.Awake();

            m_stats = GetComponent<BaseStats>();
            Utilities.CheckForNull(m_stats, nameof(m_stats));

            TryGetComponent(out m_experienceComponent);
            TryGetComponent(out m_capsuleCollider);
        }

        /*---------------------------------------------------------------------
        | --- OnEnable: Called when the object becomes enabled and active --- |
        ---------------------------------------------------------------------*/
        private void OnEnable()
        {
            if (m_experienceComponent != null)
            {
                m_experienceComponent.OnLevelUp += FullyReplenishHealth;
            }

            m_stats.OnStatModified += RecalculateMaxHealth;
        }

        /*---------------------------------------------------------------------------
        | --- OnDisable: Called when the behaviour becomes disabled or inactive --- |
        ---------------------------------------------------------------------------*/
        private void OnDisable()
        {
            if (m_experienceComponent != null)
            {
                m_experienceComponent.OnLevelUp -= FullyReplenishHealth;
            }

            m_stats.OnStatModified -= RecalculateMaxHealth;
        }

        /*-----------------------------------------------------
        | --- Start: Called before the first frame update --- |
        -----------------------------------------------------*/
        private void Start()
        {
            if (!m_hasBeenInitialized)
            {
                m_health = m_stats.GetHealth();
                m_lastKnownMaxHealth = m_health;
                m_hasBeenInitialized = true;
                OnHealthChanged?.Invoke();
            }
        }

        /*------------------------------------------------------------------------------------------------
        | --- RecalculateMaxHealth: When the maximum changes, health keeps the same percentage of it --- |
        ------------------------------------------------------------------------------------------------*/
        public void RecalculateMaxHealth()
        {
            float newMaxHealth = m_stats.GetHealth();

            if (m_hasBeenInitialized)
            {
                // 20/100 becomes 10/50 and back to 20/100; a living entity at any health above 0 stays above 0
                float scaled = m_lastKnownMaxHealth > 0f ? m_health / m_lastKnownMaxHealth * newMaxHealth : m_health;
                m_health = Mathf.Clamp(scaled, 0f, newMaxHealth);
            }

            m_lastKnownMaxHealth = newMaxHealth;
            OnHealthChanged?.Invoke();
        }

        /*---------------------------------------------------------------
        | --- TakeDamage: The Behavior of this Entity taking Damage --- |
        ---------------------------------------------------------------*/
        public void TakeDamage(GameObject instigator, float damage)
        {
            if (m_isDead)
                return;

            FactionComponent myFaction = GetComponent<FactionComponent>();
            FactionComponent attackerFaction = instigator.GetComponent<FactionComponent>();

            if (myFaction != null && attackerFaction != null)
            {
                // Prevent friendly fire
                if (!attackerFaction.IsHostileTo(myFaction))
                    return;
            }

            // A hit while evading (dodging) still lands, but deals nothing
            if (TryGetComponent(out IEvasion evasion) && evasion.IsEvading)
            {
                OnEvaded?.Invoke(instigator);
                return;
            }

            m_health = Mathf.Max(m_health - damage, 0f);     // Health stops at 0

            OnHealthChanged?.Invoke();
            OnHit?.Invoke(instigator);

            if (m_health <= 0)
            {
                HandleDeath();
                GrantExperience(instigator);
            }
        }

        /*------------------------------------------------------------------
        | --- ReplenishHealth: Replenish the Entity's Health by amount --- |
        ------------------------------------------------------------------*/
        public void ReplenishHealth(float amount)
        {
            if (m_isDead)
                return;

            m_health = Mathf.Min(m_health + amount, m_stats.GetHealth());
            OnHealthChanged?.Invoke();
        }

        /*-------------------------------------------------------------------
        | --- FullyReplenishHealth: Fully replenish the Entity's Health --- |
        -------------------------------------------------------------------*/
        public void FullyReplenishHealth()
        {
            if (m_isDead)
                return;

            m_health = m_stats.GetHealth();
            OnHealthChanged?.Invoke();
        }

        /*-------------------------------------------------------------
        | --- HandleDeath: The Behavior when this Entity has Died --- |
        -------------------------------------------------------------*/
        private void HandleDeath()
        {
            if (m_isDead)
                return;

            m_isDead = true;
            OnHealthChanged?.Invoke();

            ApplyDeathState();
            OnDeath?.Invoke();
        }

        /*----------------------------------------------------------
        | --- ApplyDeathState: Apply the Death Animation State --- |
        ----------------------------------------------------------*/
        private void ApplyDeathState()
        {
            Animator.SetTrigger(kDeath);

            if (m_capsuleCollider != null)
            {
                m_capsuleCollider.enabled = false;
            }
        }

        /*------------------------------------------------------------
        | --- GrantExperience: Give Experience to the Instigator --- |
        ------------------------------------------------------------*/
        private void GrantExperience(GameObject instigator)
        {
            if (!instigator.TryGetComponent<Experience>(out var experience)) return;

            experience.GainExperience(m_stats.GetExperienceReward());
        }

        /*-------------------------------------------------------------------------
        | --- CaptureState: Captures the current state of the Entity's Health --- |
        -------------------------------------------------------------------------*/
        public JToken CaptureState()
        {
            HealthSaveData data = new()
            {
                health = m_health,
                isDead = m_isDead
            };
            return JToken.FromObject(data);
        }

        /*------------------------------------------------------------------------------------------------------
        | --- RestoreState: Restores the Entity's Health state from saved data; unreadable data is ignored --- |
        ------------------------------------------------------------------------------------------------------*/
        public void RestoreState(JToken state)
        {
            if (!TryRead(state, out HealthSaveData data))
                return;

            m_health = data.health;
            m_isDead = data.isDead;
            m_hasBeenInitialized = true;
            m_lastKnownMaxHealth = m_stats.GetHealth();
            m_restoredHealth = data.health;      // Other components may still change the maximum during this load
            OnHealthChanged?.Invoke();

            if (m_isDead)
            {
                ApplyDeathState();
                Animator.Update(0f);
                Animator.Play(kDeath, 0, 1f);
            }
            else
            {
                // Restore the "alive" state
                Animator.Rebind();

                if (m_capsuleCollider != null)
                {
                    m_capsuleCollider.enabled = true;
                }
            }
        }

        /*---------------------------------------------------------------------------------------------------
        | --- OnRestoreCompleted: Puts the saved health back exactly, now that the maximum is final too --- |
        ---------------------------------------------------------------------------------------------------*/
        public void OnRestoreCompleted()
        {
            if (m_restoredHealth == null)
                return;

            m_lastKnownMaxHealth = m_stats.GetHealth();
            m_health = Mathf.Clamp(m_restoredHealth.Value, 0f, m_lastKnownMaxHealth);
            m_restoredHealth = null;
            OnHealthChanged?.Invoke();
        }

        /*--------------------------------------------------------------------------------------------
        | --- TryRead: Reads saved health data; false when it isn't an object of the right shape --- |
        --------------------------------------------------------------------------------------------*/
        private static bool TryRead(JToken state, out HealthSaveData data)
        {
            data = default;
            if (state is not JObject stateObject)
                return false;

            JToken health = stateObject["health"];
            if (health == null || (health.Type != JTokenType.Float && health.Type != JTokenType.Integer))
                return false;

            JToken isDead = stateObject["isDead"];
            if (isDead != null && isDead.Type != JTokenType.Boolean)
                return false;

            data.health = health.Value<float>();
            data.isDead = isDead != null && isDead.Value<bool>();
            return true;
        }
    }
}