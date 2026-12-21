using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// Every content profile in one place: the list on the left, the selected profile's inspector on the right, and
    /// buttons to create and build them. A working version; its design is redone with the rest of the UI.
    /// </summary>
    internal sealed class ContentProfilesWindow : EditorWindow
    {
        [SerializeField] private string m_SelectedGuid;

        private readonly List<ContentProfile> m_Profiles = new List<ContentProfile>();
        private ListView m_List;
        private VisualElement m_Details;

        public static void Open()
        {
            var window = GetWindow<ContentProfilesWindow>("Content Profiles");
            window.minSize = new Vector2(560, 300);
            window.Show();
        }

        private void CreateGUI()
        {
            PackageStyles.Add(rootVisualElement, "Common", "ContentProfile", "Windows");
            var toolbar = new Toolbar();
            toolbar.Add(new ToolbarButton(CreateProfile) { text = "New" });
            toolbar.Add(new ToolbarButton(() => ContentBuildActions.Build(Selected())) { text = "Build Selected" });
            toolbar.Add(new ToolbarButton(ContentBuildActions.BuildAll) { text = "Build All" });
            toolbar.Add(new ToolbarSpacer { flex = true });
            toolbar.Add(new ToolbarButton(() => BuildReportWindow.Open()) { text = "Build Report" });
            rootVisualElement.Add(toolbar);

            var split = new TwoPaneSplitView(0, 220, TwoPaneSplitViewOrientation.Horizontal);
            m_List = new ListView(m_Profiles, 20, () => new Label().WithClass("ct-window__list-item"), (element, index) =>
            {
                ContentProfile profile = m_Profiles[index];
                ((Label)element).text = profile != null ? profile.name : "(deleted)";
                element.tooltip = profile != null ? AssetDatabase.GetAssetPath(profile) : string.Empty;
            })
            {
                selectionType = SelectionType.Multiple,
            }.WithClass("ct-window__list");
            m_List.selectionChanged += _ => ShowSelected();
            split.Add(m_List);

            var scroll = new ScrollView().WithClass("ct-window__details");
            m_Details = new VisualElement();
            scroll.Add(m_Details);
            split.Add(scroll);
            rootVisualElement.Add(split);

            Reload();
            EditorApplication.projectChanged += Reload;
        }

        private void OnDestroy()
        {
            EditorApplication.projectChanged -= Reload;
        }

        private void Reload()
        {
            if (m_List == null)
            {
                return;
            }

            m_Profiles.Clear();
            m_Profiles.AddRange(ContentProfiles.FindAll());
            m_List.RefreshItems();
            int index = m_Profiles.FindIndex(p => GuidOf(p) == m_SelectedGuid);
            if (index >= 0)
            {
                m_List.SetSelectionWithoutNotify(new[] { index });
            }

            ShowSelected();
        }

        private List<ContentProfile> Selected()
        {
            return m_List.selectedItems.OfType<ContentProfile>().Where(p => p != null).ToList();
        }

        private void ShowSelected()
        {
            m_Details.Clear();
            List<ContentProfile> selected = Selected();
            if (selected.Count != 1)
            {
                string text = m_Profiles.Count == 0
                    ? "There are no content profiles yet. Create one with New."
                    : selected.Count == 0 ? "Select a profile to edit it." : $"{selected.Count} profiles selected.";
                m_Details.Add(new Label(text).WithClass("ct-window__empty"));
                return;
            }

            m_SelectedGuid = GuidOf(selected[0]);
            m_Details.Add(new InspectorElement(selected[0]));
        }

        private void CreateProfile()
        {
            ContentProfile profile = ContentProfiles.Create();
            m_SelectedGuid = GuidOf(profile);
            Reload();
        }

        private static string GuidOf(ContentProfile profile)
        {
            return profile != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(profile)) : null;
        }
    }
}
