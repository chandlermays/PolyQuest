/*---------------------------
| File: DodgeRoll.cs
| Author: Chandler Mays
----------------------------*/

namespace PolyQuest.Player
{
    // Which of the four roll clips a dodge plays (diagonals use Forward or Backward with the model turned 45 degrees).
    // The values are the Animator's DodgeRoll integer.
    public enum DodgeRoll
    {
        Forward = 0,
        Backward = 1,
        Left = 2,
        Right = 3,
    }
}