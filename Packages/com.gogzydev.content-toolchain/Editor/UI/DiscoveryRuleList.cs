using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// Edits a list of <see cref="DiscoveryRule"/>s stored with <c>[SerializeReference]</c>: one foldout per rule with
    /// its settings, a remove button, and an add menu listing every rule class in the project.
    /// </summary>
    internal sealed class DiscoveryRuleList : VisualElement
    {
        private readonly SerializedProperty m_List;
        private readonly VisualElement m_Items;
        private string m_Shape;

        public DiscoveryRuleList(SerializedProperty list, string addText)
        {
            m_List = list;
            AddToClassList("ct-rules");
            m_Items = new VisualElement().WithClass("ct-rules__items");
            Add(m_Items);

            var add = new Button(ShowAddMenu) { text = addText }.WithClass("ct-rules__add");
            Add(add);

            Rebuild();
            this.TrackSerializedObjectValue(list.serializedObject, _ => RebuildIfShapeChanged());
        }

        /// <summary>Every rule class the add menu offers: non-abstract, serializable, with a parameterless constructor.</summary>
        internal static IReadOnlyList<Type> RuleTypes()
        {
            return TypeCache.GetTypesDerivedFrom<DiscoveryRule>()
                .Where(t => !t.IsAbstract && !t.ContainsGenericParameters && t.IsSerializable && t.GetConstructor(Type.EmptyTypes) != null)
                .OrderBy(t => t.Assembly == typeof(DiscoveryRule).Assembly ? 0 : 1)
                .ThenBy(t => t.Name, StringComparer.Ordinal)
                .ToList();
        }

        private void ShowAddMenu()
        {
            var menu = new GenericMenu();
            foreach (Type type in RuleTypes())
            {
                var rule = (DiscoveryRule)Activator.CreateInstance(type);
                string group = type.Assembly == typeof(DiscoveryRule).Assembly ? string.Empty : "Project/";
                menu.AddItem(new UnityEngine.GUIContent(group + rule.DisplayName, rule.Description), false, () => AddRule(type));
            }

            menu.ShowAsContext();
        }

        private void AddRule(Type type)
        {
            m_List.serializedObject.Update();
            int index = m_List.arraySize;
            m_List.arraySize++;
            m_List.GetArrayElementAtIndex(index).managedReferenceValue = Activator.CreateInstance(type);
            m_List.serializedObject.ApplyModifiedProperties();
            Rebuild();
        }

        private void RemoveRule(int index)
        {
            m_List.serializedObject.Update();
            m_List.DeleteArrayElementAtIndex(index);
            m_List.serializedObject.ApplyModifiedProperties();
            Rebuild();
        }

        /// <summary>The list's length and rule classes: when they change (undo, another inspector), the foldouts are rebuilt.</summary>
        private string Shape()
        {
            var shape = new List<string>();
            for (int i = 0; i < m_List.arraySize; i++)
            {
                shape.Add(m_List.GetArrayElementAtIndex(i).managedReferenceFullTypename);
            }

            return string.Join("|", shape);
        }

        private void RebuildIfShapeChanged()
        {
            if (Shape() != m_Shape)
            {
                Rebuild();
            }
        }

        private void Rebuild()
        {
            m_Items.Clear();
            m_Shape = Shape();
            if (m_List.arraySize == 0)
            {
                m_Items.Add(new Label("No rules.").WithClass("ct-rules__empty"));
            }

            for (int i = 0; i < m_List.arraySize; i++)
            {
                m_Items.Add(CreateItem(m_List.GetArrayElementAtIndex(i), i));
            }
        }

        private VisualElement CreateItem(SerializedProperty element, int index)
        {
            var rule = element.managedReferenceValue as DiscoveryRule;
            var item = new VisualElement().WithClass("ct-rule");
            var header = new VisualElement().WithClass("ct-rule__header");
            var foldout = new Foldout { text = rule != null ? rule.DisplayName : "Missing rule class", value = true }.WithClass("ct-rule__foldout");
            header.Add(foldout);
            header.Add(new Button(() => RemoveRule(index)) { text = "Remove", tooltip = "Remove this rule." }.WithClass("ct-rule__remove"));
            item.Add(header);

            if (rule == null)
            {
                foldout.Add(new HelpBox("This rule's class was deleted or renamed. Restore it (rename with [MovedFrom] to keep the settings), or remove the rule.", HelpBoxMessageType.Warning));
                return item;
            }

            if (!string.IsNullOrEmpty(rule.Description))
            {
                foldout.Add(new Label(rule.Description).WithClass("ct-rule__description"));
            }

            SerializedProperty child = element.Copy();
            SerializedProperty end = element.GetEndProperty();
            bool enter = true;
            while (child.NextVisible(enter) && !SerializedProperty.EqualContents(child, end))
            {
                enter = false;
                var field = new PropertyField(child.Copy());
                field.Bind(element.serializedObject);
                foldout.Add(field);
            }

            return item;
        }
    }
}
