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

        private List<string> m_Items;

        public ScanFolderList(IEnumerable<string> folders, Action<List<string>> changed, bool header = true)
        {
            m_Items = folders.ToList();
            itemsSource = m_Items;
            makeItem = () => new TextField { isDelayed = true };
            bindItem = (element, i) =>
            {
                var field = (TextField)element;
                field.SetValueWithoutNotify(m_Items[i]);
                field.userData = i;
            };
            headerTitle = "Scan Folders";
            showFoldoutHeader = header;
            showAddRemoveFooter = true;
            reorderable = true;
            showBoundCollectionSize = false;
            virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight;
            tooltip = "Folders whose content directories register after the shipped ones, in this order (alphabetical within a folder). Use {GameFolder} and {PersistentData}; missing folders are skipped. Directories that fail are skipped with a warning.";

            RegisterCallback<ChangeEvent<string>>(change =>
            {
                if (change.target is TextField field && field.userData is int i && i < m_Items.Count)
                {
                    m_Items[i] = change.newValue;
                    changed(m_Items);
                }
            });
            itemsAdded += added =>
            {
                foreach (int i in added)
                {
                    m_Items[i] = k_NewFolder;
                }

                changed(m_Items);
                RefreshItems();
            };
            itemsRemoved += _ => EditorApplication.delayCall += () => changed(m_Items);
            itemIndexChanged += (_, _) => changed(m_Items);
        }

        /// <summary>Shows other folders, without reporting a change.</summary>
        public void SetFolders(IEnumerable<string> folders)
        {
            m_Items = folders.ToList();
            itemsSource = m_Items;
            RefreshItems();
        }
    }
}
