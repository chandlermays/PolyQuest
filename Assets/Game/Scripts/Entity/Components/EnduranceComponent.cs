/*---------------------------
| File: EnduranceComponent.cs
| Author: Chandler Mays
----------------------------*/
using System;
using UnityEngine;
//---------------------------------

namespace PolyQuest.Player
{
    /* ---------------------------------------------------------------------------------------------
     * Role: The Player's endurance: the resource dodges spend (Guild Wars 2's endurance bar).     *
     *                                                                                             *
     * Responsibilities:                                                                           *
     *      - Holds current and maximum endurance for dodges (and, later, the UI) to read.         *
     *      - Spends endurance only when there is enough for the whole cost.                       *
     *      - Refills at a steady rate whenever below the maximum, with no delay after spending.   *
     *      - Isn't saved: a new scene (a reload, or a reload after death) starts full.            *
     * ------------------------------------------------------------------------------------------- */
    public class EnduranceComponent : MonoBehaviour
    {
        [Tooltip("Maximum endurance.")]
        [SerializeField] private float m_maxEndurance = 100f;
        [Tooltip("Endurance refilled per second, starting immediately after spending.")]
        [SerializeField] private float m_refillRate = 10f;

        private float m_endurance;

        public event Action OnEnduranceChanged;

        public float Current => m_endurance;
        public float Max => m_maxEndurance;
        public float RefillRate => m_refillRate;

        /*----------------------------------------------------------------
        | --- Awake: Called when the script instance is being loaded --- |
        ----------------------------------------------------------------*/
        private void Awake()
        {
            m_endurance = m_maxEndurance;
        }

        /*-----------------------------------------
        | --- Update: Called upon every frame --- |
        -----------------------------------------*/
        private void Update()
        {
            if (m_endurance >= m_maxEndurance)
                return;

            m_endurance = Mathf.Min(m_endurance + m_refillRate * Time.deltaTime, m_maxEndurance);
            OnEnduranceChanged?.Invoke();
        }

        /*------------------------------------------------------------------------------------------------
        | --- TrySpend: Spends the amount if there is enough for all of it; otherwise spends nothing --- |
        ------------------------------------------------------------------------------------------------*/
        public bool TrySpend(float amount)
        {
            if (amount > m_endurance)
                return false;

            m_endurance -= amount;
            OnEnduranceChanged?.Invoke();
            return true;
        }

        /*--------------------------------------------------------
        | --- Refill: Fills endurance to the maximum at once --- |
        --------------------------------------------------------*/
        public void Refill()
        {
            m_endurance = m_maxEndurance;
            OnEnduranceChanged?.Invoke();
        }
    }
}