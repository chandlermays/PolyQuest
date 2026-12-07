/*---------------------------
| File: QuestItem.cs
| Author: Chandler Mays
----------------------------*/
using UnityEngine;
//---------------------------------
using PolyQuest.Quests;

namespace PolyQuest.Inventories
{
    [CreateAssetMenu(menuName = "PolyQuest/Items/Quest Item", fileName = "New Quest Item")]
    public class QuestItem : InventoryItem
    {
        [SerializeField] private Quest m_quest;
        [SerializeField] private QuestObjective m_objective;

        public Quest Quest => m_quest;
        public QuestObjective Objective => m_objective;

        /*-----------------------------------------------------------------------------------------------------------------
        | --- OnPickup: Takes the item and completes its objective, if it has one; without room it stays in the world --- |
        -----------------------------------------------------------------------------------------------------------------*/
        public override bool OnPickup(Inventory inventory, int quantity)
        {
            bool added = inventory.TryAddToAvailableSlot(this, quantity);

            // A keepsake linked to no quest (e.g. a reward token) is just an item
            if (added && m_quest != null && m_objective != null)
            {
                QuestManager questManager = inventory.GetComponent<QuestManager>();
                questManager.CompleteObjective(m_quest, m_objective);
            }
            return added;
        }
    }
}