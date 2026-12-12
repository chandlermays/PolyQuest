/*---------------------------
| File: OpposingKeys.cs
| Author: Chandler Mays
----------------------------*/

namespace PolyQuest.Player
{
    /* ---------------------------------------------------------------------------------------------
     * Role: Resolves two opposing inputs on one axis (W/S, A/D) to -1, 0 or +1.                   *
     *                                                                                             *
     * Responsibilities:                                                                           *
     *      - With only one held, that one wins.                                                   *
     *      - With both held, the one pressed most recently wins; releasing it hands back to the   *
     *        other (W held, S pressed: back up; S released: forward again).                       *
     *      - Pressed in the same update, the positive one wins.                                   *
     * ------------------------------------------------------------------------------------------- */
    public class OpposingKeys
    {
        private bool m_negativeWasHeld;
        private bool m_positiveWasHeld;
        private int m_mostRecent;

        /*----------------------------------------------------------------------------------------
        | --- Resolve: The axis value from which side is held now (-1 negative, +1 positive) --- |
        ----------------------------------------------------------------------------------------*/
        public int Resolve(bool negativeHeld, bool positiveHeld)
        {
            if (negativeHeld && !m_negativeWasHeld)
                m_mostRecent = -1;
            if (positiveHeld && !m_positiveWasHeld)
                m_mostRecent = 1;

            m_negativeWasHeld = negativeHeld;
            m_positiveWasHeld = positiveHeld;

            if (negativeHeld && positiveHeld)
                return m_mostRecent;
            if (negativeHeld)
                return -1;
            return positiveHeld ? 1 : 0;
        }

        /*--------------------------------------------------------------------
        | --- Reset: Forgets everything held (e.g. when input is locked) --- |
        --------------------------------------------------------------------*/
        public void Reset()
        {
            m_negativeWasHeld = false;
            m_positiveWasHeld = false;
            m_mostRecent = 0;
        }
    }
}