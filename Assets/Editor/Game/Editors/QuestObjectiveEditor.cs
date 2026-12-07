/*---------------------------
| File: QuestObjectiveEditor.cs
| Author: Chandler Mays
----------------------------*/
using UnityEditor;
//---------------------------------
using PolyQuest.Quests;

namespace PolyQuest.Edit
{
    /* ---------------------------------------------------------------------------------------------
     * Role: Inspector for QuestObjective.                                                         *
     *                                                                                             *
     * Responsibilities:                                                                           *
     *      - Draws every field in order, showing Takes Items only when Is Turn-In is checked.     *
     * ------------------------------------------------------------------------------------------- */
    [CustomEditor(typeof(QuestObjective))]
    public class QuestObjectiveEditor : Editor
    {
        private const string kIsTurnIn = "m_isTurnIn";
        private const string kTakesItems = "m_takesItems";

        /*------------------------------------------------------------------------------
        | --- OnInspectorGUI: Renders the custom inspector GUI in the Unity Editor --- |
        ------------------------------------------------------------------------------*/
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            bool isTurnIn = serializedObject.FindProperty(kIsTurnIn).boolValue;

            SerializedProperty property = serializedObject.GetIterator();
            for (bool enterChildren = true; property.NextVisible(enterChildren); enterChildren = false)
            {
                if (property.name == kTakesItems && !isTurnIn)
                    continue;

                using (new EditorGUI.DisabledScope(property.name == "m_Script"))
                {
                    EditorGUILayout.PropertyField(property, true);
                }
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}