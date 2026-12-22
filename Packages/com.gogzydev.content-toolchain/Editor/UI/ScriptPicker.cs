using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// A searchable list of the scripts a field accepts, in place of Unity's object picker, which lists every script in
    /// the project: the project's own types first, then one group per package, and Unity's built-in types last.
    /// </summary>
    internal sealed class ScriptPicker : AdvancedDropdown
    {
        private sealed class Item : AdvancedDropdownItem
        {
            public readonly MonoScript Script;

            public Item(string name, MonoScript script) : base(name)
            {
                Script = script;
            }
        }

        private const string k_BuiltIn = "Unity (built-in)";

        private readonly string m_Title;
        private readonly IReadOnlyList<Type> m_Types;
        private readonly Action<MonoScript> m_Picked;

        private ScriptPicker(string title, IReadOnlyList<Type> types, Action<MonoScript> picked) : base(new AdvancedDropdownState())
        {
            m_Title = title;
            m_Types = types;
            m_Picked = picked;
            minimumSize = new Vector2(240, 320);
        }

        /// <summary>Opens the picker under <paramref name="rect"/>; <paramref name="picked"/> gets the script, or null for None.</summary>
        public static void Show(Rect rect, string title, IEnumerable<Type> types, Action<MonoScript> picked)
        {
            new ScriptPicker(title, types.ToList(), picked).Show(rect);
        }

        protected override AdvancedDropdownItem BuildRoot()
        {
            var root = new AdvancedDropdownItem(m_Title);
            root.AddChild(new Item("None", null));
            var packages = new SortedDictionary<string, AdvancedDropdownItem>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> sharedNames = new HashSet<string>(m_Types.GroupBy(t => t.Name).Where(g => g.Count() > 1).Select(g => g.Key));
            foreach (Type type in m_Types.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase))
            {
                MonoScript script = ContentTypes.FindScript(type);
                if (script == null)
                {
                    continue;
                }

                string name = sharedNames.Contains(type.Name) && type.Namespace != null ? $"{type.Name} ({type.Namespace})" : type.Name;
                var item = new Item(name, script) { icon = AssetPreview.GetMiniThumbnail(script) };
                string path = AssetDatabase.GetAssetPath(script);
                if (path.StartsWith("Assets/", StringComparison.Ordinal))
                {
                    root.AddChild(item);
                    continue;
                }

                // Built-in engine types have no project path.
                string package = path.StartsWith("Packages/", StringComparison.Ordinal)
                    ? UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path)?.displayName ?? path.Split('/')[1]
                    : k_BuiltIn;
                if (!packages.TryGetValue(package, out AdvancedDropdownItem group))
                {
                    group = new AdvancedDropdownItem(package);
                    packages.Add(package, group);
                }

                group.AddChild(item);
            }

            if (packages.Count > 0)
            {
                root.AddSeparator();
                foreach (AdvancedDropdownItem group in packages.Values.OrderBy(g => g.name == k_BuiltIn))
                {
                    root.AddChild(group);
                }
            }

            return root;
        }

        protected override void ItemSelected(AdvancedDropdownItem item)
        {
            if (item is Item picked)
            {
                m_Picked(picked.Script);
            }
        }
    }
}
