/*---------------------------
| File: OpposingKeysTests.cs
| Author: Chandler Mays
----------------------------*/
using NUnit.Framework;
//---------------------------------
using PolyQuest.Player;

namespace PolyQuest.Tests
{
    public class OpposingKeysTests
    {
        /*-----------------------------------------------------------------------------------------------------------------
        | --- TheMostRecentlyPressed_Wins_AndReleasingItHandsBack: The last pressed key wins; releasing it hands back --- |
        -----------------------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("With W held, pressing S wins until S is released, then W wins again; neither cancels the other.")]
        public void TheMostRecentlyPressed_Wins_AndReleasingItHandsBack()
        {
            OpposingKeys keys = new OpposingKeys();

            int forward = keys.Resolve(negativeHeld: false, positiveHeld: true);
            int bothAfterS = keys.Resolve(negativeHeld: true, positiveHeld: true);
            int afterReleasingS = keys.Resolve(negativeHeld: false, positiveHeld: true);

            Assert.That(forward, Is.EqualTo(1));
            Assert.That(bothAfterS, Is.EqualTo(-1), "S was pressed last");
            Assert.That(afterReleasingS, Is.EqualTo(1), "forward resumes");
        }

        /*------------------------------------------------------------------------------------------------
        | --- InTheReverseOrder_TheMostRecentlyPressed_StillWins: The same rule in the reverse order --- |
        ------------------------------------------------------------------------------------------------*/
        [Test]
        [Description("The same rule in the reverse order: with S held, pressing W wins until W is released.")]
        public void InTheReverseOrder_TheMostRecentlyPressed_StillWins()
        {
            OpposingKeys keys = new OpposingKeys();

            keys.Resolve(negativeHeld: true, positiveHeld: false);
            int bothAfterW = keys.Resolve(negativeHeld: true, positiveHeld: true);
            int afterReleasingW = keys.Resolve(negativeHeld: true, positiveHeld: false);
            int neither = keys.Resolve(negativeHeld: false, positiveHeld: false);

            Assert.That(bothAfterW, Is.EqualTo(1), "W was pressed last");
            Assert.That(afterReleasingW, Is.EqualTo(-1));
            Assert.That(neither, Is.EqualTo(0));
        }
    }
}