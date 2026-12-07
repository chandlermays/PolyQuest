/*---------------------------
| File: Quest.cs
| Author: Chandler Mays
----------------------------*/
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
//---------------------------------
using PolyQuest.Inventories;

namespace PolyQuest.Quests
{
    /* ---------------------------------------------------------------------------------------------
     * Role: Represents a quest asset, defining its objectives, rewards, and metadata for use      *
     *       throughout the game's quest system.                                                   *
     *                                                                                             *
     * Responsibilities:                                                                           *
     *      - Stores a list of objectives and rewards for the quest.                               *
     *      - Lists the rewards the player may see before receiving them (Visible Rewards).        *
     *      - Provides access to quest data such as title, objectives, and rewards.                *
     *      - Supports objective lookup and validation by identifier.                              *
     *      - Handles initialization of internal data structures on enable.                        *
     *      - Allows retrieval of quest assets by name from resources.                             *
     *      - Enables checking if a specific objective exists within the quest.                    *
     *      - Designed to be referenced by quest managers, UI, and quest status tracking.          *
     * ------------------------------------------------------------------------------------------- */
    [CreateAssetMenu(menuName = "PolyQuest/Quests/Quest", fileName = "New Quest")]
    public class Quest : ScriptableObject
    {
        [SerializeField] private QuestRegion m_region;
        [SerializeField] private List<QuestObjective> m_objectives = new();
        [SerializeField] private List<Reward> m_rewards = new();

        [System.Serializable]
        public class Reward
        {
            [SerializeField] private InventoryItem m_item;
            [Min(1)][SerializeField] private int m_amount;
            [Tooltip("Left out of the quest's reward list until the player receives it (a surprise or a story reveal).")]
            [SerializeField] private bool m_isHiddenUntilReceived = false;

            public InventoryItem Item => m_item;
            public int Amount => m_amount;
            public bool IsHiddenUntilReceived => m_isHiddenUntilReceived;
        }

        public string Title                                     =>      name;
        public QuestRegion Region                               =>      m_region;
        public IReadOnlyList<QuestObjective> Objectives         =>      m_objectives;
        public int ObjectiveCount                               =>      m_objectives.Count;
        public List<Reward> Rewards                             =>      m_rewards;
        public IEnumerable<Reward> VisibleRewards               =>      m_rewards.Where(r => r != null && r.Item != null && !r.IsHiddenUntilReceived);
        public bool HasObjective(QuestObjective objective)      =>      m_objectives.Contains(objective);

        /*---------------------------------------------------------------------------
        | --- GetByName: Retrieve a Quest by its name from the Resources folder --- |
        ---------------------------------------------------------------------------*/
        public static Quest GetByName(string questName)
        {
            foreach (Quest quest in Resources.LoadAll<Quest>(""))
            {
                if (quest.name == questName)
                {
                    return quest;
                }
            }
            return null;
        }
    }
}