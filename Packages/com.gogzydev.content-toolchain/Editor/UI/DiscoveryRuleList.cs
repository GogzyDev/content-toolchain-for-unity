using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// Edits a list of <see cref="DiscoveryRule"/>s stored with <c>[SerializeReference]</c>: a titled block with an add
    /// button listing every rule class in the project, and one card per rule with its settings and a menu to move or
    /// remove it. Lists in a rule's settings show as plain lists, and Only Types as a choice among the profile's types.
    /// </summary>
    internal sealed class DiscoveryRuleList : VisualElement
    {
        private readonly SerializedProperty m_List;
        private readonly VisualElement m_Items;
        private string m_Shape;

        private readonly string m_EmptyText;

        public DiscoveryRuleList(SerializedProperty list, string title, string tooltip, string emptyText)
        {
            m_List = list;
            m_EmptyText = emptyText;
            AddToClassList("ct-rules");
            var header = new VisualElement().WithClass("ct-rules__header");
            header.Add(new Label(title) { tooltip = tooltip }.WithClass("ct-rules__title"));
            var add = new Button(ShowAddMenu) { tooltip = $"Add a rule to {title}." }.WithClass("ct-icon-button");
            add.iconImage = Background.FromTexture2D((UnityEngine.Texture2D)EditorGUIUtility.IconContent("Toolbar Plus More").image);
            header.Add(add);
            Add(header);
            m_Items = new VisualElement().WithClass("ct-rules__items");
            Add(m_Items);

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

        private void MoveRule(int index, int to)
        {
            m_List.serializedObject.Update();
            m_List.MoveArrayElement(index, to);
            m_List.serializedObject.ApplyModifiedProperties();
            Rebuild();
        }

        private void ShowRuleMenu(int index, UnityEngine.Rect rect)
        {
            var menu = new GenericMenu();
            AddItem("Move Up", index > 0, () => MoveRule(index, index - 1));
            AddItem("Move Down", index < m_List.arraySize - 1, () => MoveRule(index, index + 1));
            menu.AddSeparator(string.Empty);
            menu.AddItem(new UnityEngine.GUIContent("Remove"), false, () => RemoveRule(index));
            menu.DropDown(rect);

            void AddItem(string text, bool enabled, GenericMenu.MenuFunction action)
            {
                if (enabled)
                {
                    menu.AddItem(new UnityEngine.GUIContent(text), false, action);
                }
                else
                {
                    menu.AddDisabledItem(new UnityEngine.GUIContent(text));
                }
            }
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
                m_Items.Add(new Label(m_EmptyText).WithClass("ct-rules__empty"));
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
            var foldout = new Foldout { text = rule != null ? rule.DisplayName : "Missing rule class", value = true }.WithClass("ct-rule__foldout");
            var menu = new Button { tooltip = "Move or remove this rule." }.WithClass("ct-icon-button").WithClass("ct-rule__menu");
            menu.iconImage = Background.FromTexture2D((UnityEngine.Texture2D)EditorGUIUtility.IconContent("_Menu").image);
            menu.clicked += () => ShowRuleMenu(index, menu.worldBound);
            foldout.Q<Toggle>().Q(className: Toggle.inputUssClassName).Add(menu);
            item.Add(foldout);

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
                SerializedProperty property = child.Copy();
                if (property.name == "m_OnlyTypes")
                {
                    foldout.Add(OnlyTypesField(property));
                }
                else if (property.isArray && property.propertyType != SerializedPropertyType.String)
                {
                    foldout.Add(ListField(property));
                }
                else
                {
                    var field = new PropertyField(property);
                    field.Bind(element.serializedObject);
                    foldout.Add(field);
                }
            }

            return item;
        }

        // A list without the foldout and size field a PropertyField adds: its name above, the entries in a box.
        private static VisualElement ListField(SerializedProperty property)
        {
            var box = new VisualElement().WithClass("ct-rule__list");
            box.Add(new Label(property.displayName) { tooltip = property.tooltip }.WithClass("ct-rule__list-label"));
            var list = new ListView
            {
                reorderable = true,
                reorderMode = ListViewReorderMode.Animated,
                showAddRemoveFooter = true,
                showBorder = true,
                showFoldoutHeader = false,
                showBoundCollectionSize = false,
                virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight,
                bindingPath = property.propertyPath,
            };
            list.Bind(property.serializedObject);
            box.Add(list);
            return box;
        }

        // Only Types narrows a rule to some of the profile's content types (or types derived from them), so it's a choice
        // among those, not a list of any scripts.
        private static VisualElement OnlyTypesField(SerializedProperty property)
        {
            string path = property.propertyPath;
            SerializedObject profile = property.serializedObject;
            var field = new MenuField(property.displayName, rect => Menu().DropDown(rect)) { tooltip = property.tooltip };

            List<MonoScript> Chosen()
            {
                SerializedProperty list = profile.FindProperty(path);
                return Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue as MonoScript).ToList();
            }

            void Set(List<MonoScript> scripts)
            {
                profile.Update();
                SerializedProperty list = profile.FindProperty(path);
                list.arraySize = scripts.Count;
                for (int i = 0; i < scripts.Count; i++)
                {
                    list.GetArrayElementAtIndex(i).objectReferenceValue = scripts[i];
                }

                profile.ApplyModifiedProperties();
            }

            GenericMenu Menu()
            {
                profile.Update();
                List<MonoScript> chosen = Chosen();
                var menu = new GenericMenu();
                menu.AddItem(new UnityEngine.GUIContent("All Content Types"), chosen.Count == 0, () => Set(new List<MonoScript>()));
                menu.AddSeparator(string.Empty);
                foreach (MonoScript script in Offered(profile).Union(chosen.Where(c => c != null)))
                {
                    bool on = chosen.Contains(script);
                    menu.AddItem(new UnityEngine.GUIContent(script.name), on, () =>
                    {
                        List<MonoScript> next = Chosen();
                        if (on)
                        {
                            next.Remove(script);
                        }
                        else
                        {
                            next.Add(script);
                        }

                        Set(next);
                    });
                }

                return menu;
            }

            void Refresh()
            {
                List<MonoScript> chosen = Chosen();
                field.SetValueWithoutNotify(chosen.Count == 0 ? "All Content Types" : string.Join(", ", chosen.Select(s => s != null ? s.name : "Missing")));
            }

            field.TrackPropertyValue(property, _ => Refresh());
            Refresh();
            return field;
        }

        // The profile's content types and every type derived from them.
        private static IEnumerable<MonoScript> Offered(SerializedObject profile)
        {
            SerializedProperty types = profile.FindProperty("m_ContentTypes");
            List<Type> bases = Enumerable.Range(0, types.arraySize)
                .Select(i => (types.GetArrayElementAtIndex(i).FindPropertyRelative("m_Script").objectReferenceValue as MonoScript)?.GetClass())
                .Where(t => t != null)
                .ToList();
            return ContentTypes.Candidates.Where(t => bases.Any(b => b.IsAssignableFrom(t))).Select(ContentTypes.FindScript).Where(s => s != null);
        }
    }
}
