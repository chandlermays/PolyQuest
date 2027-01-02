/*---------------------------
| File: IEvasion.cs
| Author: Chandler Mays
----------------------------*/

namespace PolyQuest.Components
{
    // Something on an entity that can make it evade hits (the Player's dodge). While IsEvading, HealthComponent
    // lets hits land but deals no damage, raising OnEvaded instead of OnHit.
    public interface IEvasion
    {
        bool IsEvading { get; }
    }
}