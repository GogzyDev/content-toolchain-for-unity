using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// An editable, reorderable list of scan folders, shared by the project settings and the build profile override so
    /// both behave and explain the tokens the same way.
    /// </summary>
    internal sealed class ScanFolderList : ListView
    {
        private const string k_NewFolder = "{PersistentData}/Mods";

        public ScanFolderList(IEnumerable<string> folders, Action<List<string>> changed)
        {
            var items = folders.ToList();
            itemsSource = items;
            makeItem = () => new TextField { isDelayed = true };
            bindItem = (element, i) =>
            {
                var field = (TextField)element;
                field.SetValueWithoutNotify(items[i]);
                field.userData = i;
            };
            headerTitle = "Scan Folders";
            showFoldoutHeader = true;
            showAddRemoveFooter = true;
            reorderable = true;
            showBoundCollectionSize = false;
            virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight;
            tooltip = "Folders whose content directories register after the shipped ones, in this order (alphabetical within a folder). Use {GameFolder} and {PersistentData}; missing folders are skipped. Directories that fail are skipped with a warning.";

            RegisterCallback<ChangeEvent<string>>(change =>
            {
                if (change.target is TextField field && field.userData is int i && i < items.Count)
                {
                    items[i] = change.newValue;
                    changed(items);
                }
            });
            itemsAdded += added =>
            {
                foreach (int i in added)
                {
                    items[i] = k_NewFolder;
                }

                changed(items);
                RefreshItems();
            };
            itemsRemoved += _ => EditorApplication.delayCall += () => changed(items);
            itemIndexChanged += (_, _) => changed(items);
        }
    }
}
