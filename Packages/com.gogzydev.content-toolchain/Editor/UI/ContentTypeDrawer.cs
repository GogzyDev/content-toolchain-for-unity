using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// One content type entry: the script and how its assets are included on one line, and for Indexed types a second
    /// line choosing the key and the values from the type's fields (or the attributes, when nothing is chosen).
    /// </summary>
    [CustomPropertyDrawer(typeof(ContentType))]
    internal sealed class ContentTypeDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var entry = new VisualElement().WithClass("ct-content-type-entry");
            var row = new VisualElement().WithClass("ct-content-type");
            var script = new ObjectField { objectType = typeof(MonoScript), allowSceneObjects = false }.WithClass("ct-content-type__script");
            script.BindProperty(property.FindPropertyRelative("m_Script"));
            script.tooltip = "The script of a runtime ScriptableObject type. Assets of derived types are included too.";
            row.Add(script);

            var mode = new EnumField().WithClass("ct-content-type__mode");
            mode.BindProperty(property.FindPropertyRelative("m_Mode"));
            mode.tooltip = "Root: every asset loads when its directory is registered. Indexed: assets load one at a time by key, through a generated index.";
            row.Add(mode);
            entry.Add(row);

            var index = new VisualElement().WithClass("ct-content-type__index");
            var key = new Button().WithClass("ct-content-type__key");
            key.tooltip = "The field that identifies each asset. Click to choose.";
            var values = new Button().WithClass("ct-content-type__values");
            values.tooltip = "The fields copied into the index, so queries can filter without loading assets. Click to choose.";
            index.Add(key);
            index.Add(values);
            entry.Add(index);

            SerializedProperty keyPath = property.FindPropertyRelative("m_KeyPath");
            SerializedProperty valuePaths = property.FindPropertyRelative("m_ValuePaths");
            key.clicked += () => KeyMenu(property, keyPath).ShowAsContext();
            values.clicked += () => ValuesMenu(property, valuePaths).ShowAsContext();

            void Refresh()
            {
                Type type = TypeOf(property);
                bool indexed = property.FindPropertyRelative("m_Mode").enumValueIndex == (int)ContentTypeMode.Indexed;
                index.EnableInClassList("ct-hidden", !indexed || type == null);
                if (!indexed || type == null)
                {
                    return;
                }

                ContentIndexGenerator.Plan plan = ContentIndexGenerator.MakePlan(Entry(property));
                string keyName = plan.Key?.Path ?? "none";
                key.text = string.IsNullOrEmpty(keyPath.stringValue) ? $"Key: {keyName} ([ContentKey])" : $"Key: {keyName}";
                string valueNames = plan.Values.Count > 0 ? string.Join(", ", plan.Values.Select(v => v.Path)) : "none";
                values.text = valuePaths.arraySize == 0 ? $"Values: {valueNames} ([ContentIndexValue])" : $"Values: {valueNames}";
            }

            entry.TrackPropertyValue(property, _ => Refresh());
            Refresh();
            return entry;
        }

        private static GenericMenu KeyMenu(SerializedProperty property, SerializedProperty keyPath)
        {
            var menu = new GenericMenu();
            Type type = TypeOf(property);
            menu.AddItem(new UnityEngine.GUIContent("Use [ContentKey]"), string.IsNullOrEmpty(keyPath.stringValue), () => Set(keyPath, string.Empty));
            menu.AddSeparator(string.Empty);
            foreach (IndexFields.Field field in type != null ? IndexFields.Eligible(type) : new List<IndexFields.Field>())
            {
                string path = field.Path;
                menu.AddItem(new UnityEngine.GUIContent(path.Replace('.', '/') + $" ({field.Type.Name})"), keyPath.stringValue == path, () => Set(keyPath, path));
            }

            return menu;
        }

        private static GenericMenu ValuesMenu(SerializedProperty property, SerializedProperty valuePaths)
        {
            var menu = new GenericMenu();
            Type type = TypeOf(property);
            List<string> chosen = Enumerable.Range(0, valuePaths.arraySize).Select(i => valuePaths.GetArrayElementAtIndex(i).stringValue).ToList();
            menu.AddItem(new UnityEngine.GUIContent("Use [ContentIndexValue]"), chosen.Count == 0, () => SetList(valuePaths, new List<string>()));
            menu.AddSeparator(string.Empty);
            foreach (IndexFields.Field field in type != null ? IndexFields.Eligible(type) : new List<IndexFields.Field>())
            {
                string path = field.Path;
                bool on = chosen.Contains(path);
                menu.AddItem(new UnityEngine.GUIContent(path.Replace('.', '/') + $" ({field.Type.Name})"), on, () =>
                {
                    var next = new List<string>(chosen);
                    if (on)
                    {
                        next.Remove(path);
                    }
                    else
                    {
                        next.Add(path);
                    }

                    SetList(valuePaths, next);
                });
            }

            return menu;
        }

        private static void Set(SerializedProperty property, string value)
        {
            property.stringValue = value;
            property.serializedObject.ApplyModifiedProperties();
        }

        private static void SetList(SerializedProperty property, List<string> values)
        {
            property.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
            {
                property.GetArrayElementAtIndex(i).stringValue = values[i];
            }

            property.serializedObject.ApplyModifiedProperties();
        }

        private static Type TypeOf(SerializedProperty property)
        {
            return (property.FindPropertyRelative("m_Script").objectReferenceValue as MonoScript)?.GetClass();
        }

        private static ContentType Entry(SerializedProperty property)
        {
            var script = property.FindPropertyRelative("m_Script").objectReferenceValue as MonoScript;
            SerializedProperty values = property.FindPropertyRelative("m_ValuePaths");
            return new ContentType(script, property.FindPropertyRelative("m_KeyPath").stringValue, Enumerable.Range(0, values.arraySize).Select(i => values.GetArrayElementAtIndex(i).stringValue));
        }
    }
}
