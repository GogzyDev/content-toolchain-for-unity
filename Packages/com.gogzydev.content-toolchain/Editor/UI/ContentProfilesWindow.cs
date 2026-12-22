using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// Every content profile in one place, beside File > Build Profiles: a searchable list on the left with a context
    /// menu to find, duplicate or delete a profile, the selected profile's inspector on the right under its name, and
    /// buttons to create and build them.
    /// </summary>
    internal sealed class ContentProfilesWindow : EditorWindow
    {
        [SerializeField] private string m_SelectedGuid;

        private readonly List<ContentProfile> m_All = new List<ContentProfile>();
        private readonly List<ContentProfile> m_Profiles = new List<ContentProfile>();
        private string m_Filter = string.Empty;
        private ListView m_List;
        private ToolbarButton m_BuildSelected;
        private VisualElement m_Details;

        // Beside File > Build Profiles (priority 210), where players are set up too.
        [MenuItem("File/Content Profiles", priority = 210)]
        public static void Open()
        {
            var window = GetWindow<ContentProfilesWindow>("Content Profiles");
            window.minSize = new Vector2(560, 300);
            window.Show();
        }

        private void CreateGUI()
        {
            titleContent = new GUIContent("Content Profiles", AssetPreview.GetMiniTypeThumbnail(typeof(ContentProfile)));
            PackageStyles.Add(rootVisualElement, "Common", "ContentProfile", "Windows");
            var toolbar = new Toolbar();
            toolbar.Add(new ToolbarButton(CreateProfile) { text = "New", tooltip = "Create a content profile." });
            m_BuildSelected = new ToolbarButton(() => ContentBuildActions.Build(Selected())) { text = "Build Selected", tooltip = "Build the selected profiles for the active build target." };
            toolbar.Add(m_BuildSelected);
            toolbar.Add(new ToolbarButton(ContentBuildActions.BuildAll) { text = "Build All", tooltip = "Build every content profile for the active build target." });
            toolbar.Add(new ToolbarSpacer { flex = true });
            toolbar.Add(new ToolbarButton(() => BuildReportWindow.Open()) { text = "Build Report", tooltip = "Show the last content build." });
            rootVisualElement.Add(toolbar);

            var split = new TwoPaneSplitView(0, 220, TwoPaneSplitViewOrientation.Horizontal);
            var left = new VisualElement().WithClass("ct-window__side");
            var search = new ToolbarSearchField().WithClass("ct-window__search");
            search.RegisterValueChangedCallback(evt =>
            {
                m_Filter = evt.newValue ?? string.Empty;
                Reload();
            });
            left.Add(search);
            m_List = new ListView(m_Profiles, 20, MakeItem, BindItem)
            {
                selectionType = SelectionType.Multiple,
            }.WithClass("ct-window__list");
            m_List.selectionChanged += _ => ShowSelected();
            left.Add(m_List);
            split.Add(left);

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

        private VisualElement MakeItem()
        {
            var row = new VisualElement().WithClass("ct-window__list-item");
            row.Add(new Image().WithClass("ct-window__list-icon"));
            row.Add(new Label().WithClass("ct-window__list-name"));
            row.AddManipulator(new ContextualMenuManipulator(evt =>
            {
                if (row.userData is ContentProfile profile)
                {
                    evt.menu.AppendAction("Show in Project", _ => EditorGUIUtility.PingObject(profile));
                    evt.menu.AppendAction("Duplicate", _ => Duplicate(profile));
                    evt.menu.AppendAction("Delete", _ => Delete(profile));
                }
            }));
            return row;
        }

        private void BindItem(VisualElement row, int index)
        {
            ContentProfile profile = m_Profiles[index];
            row.userData = profile;
            row.Q<Label>().text = profile != null ? profile.name : "(deleted)";
            row.Q<Image>().image = profile != null ? AssetPreview.GetMiniThumbnail(profile) : null;
            row.tooltip = profile != null ? AssetDatabase.GetAssetPath(profile) : string.Empty;
        }

        private void Reload()
        {
            if (m_List == null)
            {
                return;
            }

            m_All.Clear();
            m_All.AddRange(ContentProfiles.FindAll());
            m_Profiles.Clear();
            m_Profiles.AddRange(m_All.Where(p => p != null && p.name.IndexOf(m_Filter, System.StringComparison.OrdinalIgnoreCase) >= 0));
            m_List.RefreshItems();
            int index = m_Profiles.FindIndex(p => GuidOf(p) == m_SelectedGuid);
            m_List.SetSelectionWithoutNotify(index >= 0 ? new[] { index } : new int[0]);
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
            m_BuildSelected.SetEnabled(selected.Count > 0);
            if (selected.Count != 1)
            {
                string text = m_All.Count == 0 ? "There are no content profiles yet. Create one with New."
                    : m_Profiles.Count == 0 ? $"No profile is named like '{m_Filter}'."
                    : selected.Count == 0 ? "Select a profile to edit it."
                    : $"{selected.Count} profiles selected. Build them with Build Selected.";
                m_Details.Add(new Label(text).WithClass("ct-window__empty"));
                return;
            }

            ContentProfile profile = selected[0];
            m_SelectedGuid = GuidOf(profile);
            var header = new VisualElement().WithClass("ct-window__header");
            header.Add(new Image { image = AssetPreview.GetMiniThumbnail(profile) }.WithClass("ct-window__header-icon"));
            var titles = new VisualElement().WithClass("ct-window__header-titles");
            titles.Add(new Label(profile.name).WithClass("ct-window__header-name"));
            titles.Add(new Label(AssetDatabase.GetAssetPath(profile)).WithClass("ct-window__header-path"));
            header.Add(titles);
            var find = new Button(() => EditorGUIUtility.PingObject(profile)) { tooltip = "Show the profile in the Project window." }.WithClass("ct-icon-button");
            find.iconImage = Background.FromTexture2D((Texture2D)EditorGUIUtility.IconContent("Folder Icon").image);
            header.Add(find);
            m_Details.Add(header);
            m_Details.Add(new InspectorElement(profile));
        }

        private void CreateProfile()
        {
            ContentProfile profile = ContentProfiles.Create();
            m_SelectedGuid = GuidOf(profile);
            Reload();
        }

        private void Duplicate(ContentProfile profile)
        {
            string path = AssetDatabase.GetAssetPath(profile);
            string copy = AssetDatabase.GenerateUniqueAssetPath(path);
            if (AssetDatabase.CopyAsset(path, copy))
            {
                m_SelectedGuid = AssetDatabase.AssetPathToGUID(copy);
                Reload();
            }
        }

        private static void Delete(ContentProfile profile)
        {
            string path = AssetDatabase.GetAssetPath(profile);
            if (EditorUtility.DisplayDialog("Delete Content Profile", $"Delete '{profile.name}'? It moves to the system's trash, and build profiles stop building or shipping it.\n\n{path}", "Delete", "Cancel"))
            {
                AssetDatabase.MoveAssetToTrash(path);
            }
        }

        private static string GuidOf(ContentProfile profile)
        {
            return profile != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(profile)) : null;
        }
    }
}
