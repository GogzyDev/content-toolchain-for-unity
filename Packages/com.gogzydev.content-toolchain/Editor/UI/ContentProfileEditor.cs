using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// The content profile inspector: a status line with the Build button and the check results, then folding sections
    /// for the settings, the content types, the rules, the players, and a preview of what it would ship, grouped by
    /// content type with the reason each asset was found. Discovery touches the AssetDatabase, so it reruns at most once
    /// per editor frame after a change.
    /// </summary>
    [CustomEditor(typeof(ContentProfile))]
    internal sealed class ContentProfileEditor : UnityEditor.Editor
    {
        /// <summary>One row of the preview: a group header or an asset.</summary>
        private readonly struct PreviewRow
        {
            public readonly string Header;
            public readonly ContentType? Type;
            public readonly int Count;
            public readonly DiscoveredAsset Asset;
            public readonly bool Excluded;

            public PreviewRow(string header, ContentType? type, int count, DiscoveredAsset asset, bool excluded)
            {
                Header = header;
                Type = type;
                Count = count;
                Asset = asset;
                Excluded = excluded;
            }
        }

        private Image m_StatusIcon;
        private Label m_StatusText;
        private TextField m_BuildName;
        private TextField m_ResolvedOutput;
        private PropertyField m_UseArchive;
        private Button m_ShowOutput;
        private string m_OutputFolder;
        private VisualElement m_Issues;
        private InspectorSection m_TypesSection;
        private InspectorSection m_RulesSection;
        private InspectorSection m_PreviewSection;
        private ListView m_Preview;
        private Label m_PreviewEmpty;
        private string m_Filter = string.Empty;
        private DiscoveryResult m_Discovery;
        private readonly List<PreviewRow> m_Rows = new List<PreviewRow>();
        private bool m_RefreshQueued;
        private readonly Dictionary<string, string> m_Keys = new Dictionary<string, string>();

        public override VisualElement CreateInspectorGUI()
        {
            var profile = (ContentProfile)target;
            var root = new VisualElement().WithClass("ct-profile");
            PackageStyles.Add(root, "Common", "ContentProfile");

            var status = new VisualElement().WithClass("ct-status");
            m_StatusIcon = new Image().WithClass("ct-status__icon");
            m_StatusText = new Label().WithClass("ct-status__text");
            status.Add(m_StatusIcon);
            status.Add(m_StatusText);
            status.Add(new Button(() => ContentBuildActions.Build(profile)) { text = "Build", tooltip = "Build this profile's content directory for the active build target." }.WithClass("ct-status__build"));
            root.Add(status);
            m_Issues = new VisualElement().WithClass("ct-issues");
            root.Add(m_Issues);

            var settings = new InspectorSection("Profile.Settings", "Settings", "The content directory's name, where it's built and how.");
            m_BuildName = new TextField("Build Name") { tooltip = "The content directory's name. Empty: the profile's name." }.WithClass(BaseField<string>.alignedFieldUssClassName);
            m_BuildName.BindProperty(serializedObject.FindProperty("m_BuildName"));
            m_BuildName.textEdition.hidePlaceholderOnFocus = false;
            settings.Add(m_BuildName);
            settings.Add(new PropertyField(serializedObject.FindProperty("m_OutputPath")));
            var resolved = new VisualElement().WithClass("ct-output");
            m_ResolvedOutput = new TextField("Output Folder") { isReadOnly = true, focusable = false, tooltip = "Where the output path leads for the active build target." }.WithClass(BaseField<string>.alignedFieldUssClassName).WithClass("ct-output__folder");
            resolved.Add(m_ResolvedOutput);
            m_ShowOutput = new Button(() => EditorUtility.RevealInFinder(m_OutputFolder)) { tooltip = "Show the built content directory." }.WithClass("ct-icon-button");
            m_ShowOutput.iconImage = Background.FromTexture2D((UnityEngine.Texture2D)EditorGUIUtility.IconContent("FolderOpened Icon").image);
            resolved.Add(m_ShowOutput);
            settings.Add(resolved);
            settings.Add(new PropertyField(serializedObject.FindProperty("m_Compression")));
            m_UseArchive = new PropertyField(serializedObject.FindProperty("m_UseArchive"));
            settings.Add(m_UseArchive);
            settings.Add(new PropertyField(serializedObject.FindProperty("m_WriteTypeTrees")));
            root.Add(settings);

            m_TypesSection = new InspectorSection("Profile.ContentTypes", "Content Types", "The ScriptableObject types this content directory ships. Root: every asset loads when the directory is registered. Indexed: assets load one at a time by key.");
            var types = new ListView
            {
                reorderable = true,
                reorderMode = ListViewReorderMode.Animated,
                showAddRemoveFooter = true,
                showBorder = true,
                showFoldoutHeader = false,
                showBoundCollectionSize = false,
                virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight,
                bindingPath = "m_ContentTypes",
            }.WithClass("ct-content-types");
            m_TypesSection.Add(types);
            root.Add(m_TypesSection);

            m_RulesSection = new InspectorSection("Profile.Rules", "Rules", "Which assets of the content types the profile ships.");
            m_RulesSection.Add(new DiscoveryRuleList(serializedObject.FindProperty("m_IncludeRules"), "Include", "The profile takes every asset these rules find.", "No rules: the profile ships nothing. Add one with +."));
            m_RulesSection.Add(new DiscoveryRuleList(serializedObject.FindProperty("m_ExcludeRules"), "Exclude", "Assets these rules find are left out, even when an include rule finds them.", "Nothing is excluded."));
            root.Add(m_RulesSection);

            var players = new InspectorSection("Profile.Players", "Players", "The player build profiles that build this content before themselves or ship it.");
            players.Add(Players(profile));
            root.Add(players);

            m_PreviewSection = new InspectorSection("Profile.Preview", "Preview", "What the profile would ship now, and why each asset was found. Click an asset to find it in the Project window.");
            var search = new ToolbarSearchField().WithClass("ct-preview__search");
            search.RegisterValueChangedCallback(evt =>
            {
                m_Filter = evt.newValue ?? string.Empty;
                ShowPreview();
            });
            m_PreviewSection.Add(search);
            m_Preview = new ListView(m_Rows, 20, MakeRow, BindRow)
            {
                selectionType = SelectionType.None,
                virtualizationMethod = CollectionVirtualizationMethod.FixedHeight,
            }.WithClass("ct-preview");
            m_PreviewSection.Add(m_Preview);
            m_PreviewEmpty = new Label().WithClass("ct-preview__empty");
            m_PreviewSection.Add(m_PreviewEmpty);
            root.Add(m_PreviewSection);

            types.Bind(serializedObject);
            root.TrackSerializedObjectValue(serializedObject, _ => QueueRefresh(root));
            root.RegisterCallback<AttachToPanelEvent>(_ => EditorApplication.projectChanged += OnProjectChanged);
            root.RegisterCallback<DetachFromPanelEvent>(_ => EditorApplication.projectChanged -= OnProjectChanged);

            void OnProjectChanged()
            {
                QueueRefresh(root);
            }

            Refresh();
            return root;
        }

        // Links are edited in each build profile's Content section; without it, they're edited here.
        private static VisualElement Players(ContentProfile profile)
        {
            var players = new VisualElement().WithClass("ct-players");
            if (BuildProfileSection.IsAvailable)
            {
                List<(BuildProfile Profile, ContentBuildMode Mode)> linked = ContentPlayerLink.PlayersOf(profile);
                foreach ((BuildProfile player, ContentBuildMode mode) in linked)
                {
                    var row = new VisualElement { tooltip = $"{AssetDatabase.GetAssetPath(player)}\nClick to find it." }.WithClass("ct-players__row");
                    row.Add(new Image { image = AssetPreview.GetMiniThumbnail(player) }.WithClass("ct-link__icon"));
                    row.Add(new Label(player.name).WithClass("ct-players__name"));
                    row.Add(new Label(LinkModeField.Label(mode)).WithClass("ct-players__mode"));
                    row.RegisterCallback<ClickEvent>(_ => EditorGUIUtility.PingObject(player));
                    players.Add(row);
                }

                var footer = new VisualElement().WithClass("ct-players__footer");
                footer.Add(new Label((linked.Count == 0 ? "No player links it. " : string.Empty) + "Players link content in their build profile's Content section.").WithClass("ct-section__description"));
                footer.Add(new Button(() => EditorApplication.ExecuteMenuItem("File/Build Profiles")) { text = "Build Profiles", tooltip = "Open File > Build Profiles." });
                players.Add(footer);
                return players;
            }

            List<(BuildProfile Profile, ContentPlayerLink Link)> all = ContentPlayerLink.FindAll();
            if (all.Count == 0)
            {
                players.Add(new Label("The project has no build profile assets. Create one in File > Build Profiles to link content to its players.").WithClass("ct-section__description"));
            }

            foreach ((BuildProfile player, ContentPlayerLink link) in all)
            {
                players.Add(new LinkModeField(player, link != null ? link.ModeOf(profile) : null, mode =>
                {
                    if (mode != null || ContentPlayerLink.Of(player) != null)
                    {
                        ContentPlayerLink.GetOrAdd(player).SetMode(profile, mode);
                    }
                }));
            }

            return players;
        }

        private void QueueRefresh(VisualElement root)
        {
            if (m_RefreshQueued)
            {
                return;
            }

            m_RefreshQueued = true;
            root.schedule.Execute(() =>
            {
                m_RefreshQueued = false;
                Refresh();
            });
        }

        private void Refresh()
        {
            var profile = (ContentProfile)target;
            if (profile == null)
            {
                return;
            }

            m_BuildName.textEdition.placeholder = profile.name;
            m_OutputFolder = ContentOutputPath.Resolve(profile, EditorUserBuildSettings.activeBuildTarget);
            m_ResolvedOutput.SetValueWithoutNotify(m_OutputFolder != null ? ContentOutputPath.ForDisplay(m_OutputFolder) : string.Empty);
            m_UseArchive.EnableInClassList("ct-hidden", profile.Compression != ContentCompression.Uncompressed);
            m_ShowOutput.SetEnabled(m_OutputFolder != null && System.IO.Directory.Exists(m_OutputFolder));
            m_TypesSection.Badge = profile.ContentTypes.Count.ToString();
            m_RulesSection.Badge = $"{profile.IncludeRules.Count} include, {profile.ExcludeRules.Count} exclude";

            CheckReport report = ContentChecks.Run(profile);
            m_Discovery = report.Discoveries[0];
            m_Keys.Clear();
            foreach (ContentType entry in profile.ContentTypes.Where(t => t.Mode == ContentTypeMode.Indexed && t.Type != null))
            {
                List<string> paths = m_Discovery.Assets.Where(a => a.ContentType.Type == entry.Type).Select(a => a.Path).ToList();
                ContentIndexGenerator.Result keys = ContentIndexGenerator.Generate(entry, paths);
                foreach (KeyValuePair<string, string> pair in keys.KeysByPath)
                {
                    m_Keys[pair.Key] = pair.Value;
                }

                if (keys.Index != null)
                {
                    DestroyImmediate(keys.Index);
                }
            }

            ShowStatus(report.Issues);
            ShowPreview();
        }

        private void ShowStatus(IReadOnlyList<CheckIssue> issues)
        {
            int errors = issues.Count(i => i.Severity == CheckSeverity.Error);
            int warnings = issues.Count - errors;
            int roots = m_Discovery.Assets.Count(a => a.ContentType.Mode == ContentTypeMode.Root);
            string assets = $"{m_Discovery.Assets.Count} {Plural(m_Discovery.Assets.Count, "asset")}: {roots} {Plural(roots, "root")}, {m_Discovery.Assets.Count - roots} indexed";
            string icon = errors > 0 ? "console.erroricon.sml" : warnings > 0 ? "console.warnicon.sml" : "GreenCheckmark";
            m_StatusIcon.image = EditorGUIUtility.IconContent(icon).image;
            var problems = new List<string>();
            if (errors > 0)
            {
                problems.Add($"{errors} {Plural(errors, "error")}");
            }

            if (warnings > 0)
            {
                problems.Add($"{warnings} {Plural(warnings, "warning")}");
            }

            m_StatusText.text = problems.Count > 0 ? $"{string.Join(", ", problems)}. {assets}." : $"Ready to build. {assets}.";

            m_Issues.Clear();
            foreach (CheckIssue issue in issues.OrderByDescending(i => i.Severity))
            {
                string message = issue.Message.Length > 0 ? char.ToUpperInvariant(issue.Message[0]) + issue.Message.Substring(1) : issue.Message;
                var box = new HelpBox(message, issue.Severity == CheckSeverity.Error ? HelpBoxMessageType.Error : HelpBoxMessageType.Warning).WithClass("ct-issue");
                if (issue.Context != null && issue.Context != target)
                {
                    box.tooltip = "Click to find the object.";
                    box.RegisterCallback<ClickEvent>(_ => EditorGUIUtility.PingObject(issue.Context));
                }

                m_Issues.Add(box);
            }
        }

        private static string Plural(int count, string word)
        {
            return count == 1 ? word : word + "s";
        }

        private void ShowPreview()
        {
            m_Rows.Clear();
            if (m_Discovery == null)
            {
                return;
            }

            m_PreviewSection.Badge = $"{m_Discovery.Assets.Count} {Plural(m_Discovery.Assets.Count, "asset")}" + (m_Discovery.Excluded.Count > 0 ? $", {m_Discovery.Excluded.Count} excluded" : string.Empty);
            bool Matches(DiscoveredAsset asset)
            {
                return m_Filter.Length == 0 || asset.Path.IndexOf(m_Filter, System.StringComparison.OrdinalIgnoreCase) >= 0
                    || (m_Keys.TryGetValue(asset.Path, out string key) && key != null && key.IndexOf(m_Filter, System.StringComparison.OrdinalIgnoreCase) >= 0);
            }

            foreach (IGrouping<MonoScript, DiscoveredAsset> group in m_Discovery.Assets.Where(Matches).GroupBy(a => a.ContentType.Script).OrderBy(g => g.Key != null ? g.Key.name : string.Empty))
            {
                ContentType type = group.First().ContentType;
                m_Rows.Add(new PreviewRow(type.Type != null ? type.Type.Name : "Missing type", type, group.Count(), null, false));
                m_Rows.AddRange(group.OrderBy(a => a.Path).Select(asset => new PreviewRow(null, null, 0, asset, false)));
            }

            List<DiscoveredAsset> excluded = m_Discovery.Excluded.Where(Matches).ToList();
            if (excluded.Count > 0)
            {
                m_Rows.Add(new PreviewRow("Excluded", null, excluded.Count, null, true));
                m_Rows.AddRange(excluded.OrderBy(a => a.Path).Select(asset => new PreviewRow(null, null, 0, asset, true)));
            }

            m_PreviewEmpty.text = m_Filter.Length > 0 ? $"No asset matches '{m_Filter}'." : "The rules find no assets of the content types.";
            m_PreviewEmpty.EnableInClassList("ct-hidden", m_Rows.Count > 0);
            m_Preview.EnableInClassList("ct-hidden", m_Rows.Count == 0);
            m_Preview.RefreshItems();
        }

        private static VisualElement MakeRow()
        {
            var row = new VisualElement().WithClass("ct-preview__row");
            row.Add(new Image().WithClass("ct-preview__icon"));
            row.Add(new Label().WithClass("ct-preview__name"));
            row.Add(new Label().WithClass("ct-preview__mode"));
            row.Add(new Label().WithClass("ct-preview__folder"));
            row.Add(new Label().WithClass("ct-preview__detail"));
            row.RegisterCallback<ClickEvent>(evt =>
            {
                if (row.userData is string path)
                {
                    UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(path);
                    if (evt.clickCount == 2)
                    {
                        Selection.activeObject = asset;
                    }
                    else
                    {
                        EditorGUIUtility.PingObject(asset);
                    }
                }
            });
            return row;
        }

        private void BindRow(VisualElement row, int index)
        {
            PreviewRow data = m_Rows[index];
            var icon = row.Q<Image>(className: "ct-preview__icon");
            var name = row.Q<Label>(className: "ct-preview__name");
            var mode = row.Q<Label>(className: "ct-preview__mode");
            var folder = row.Q<Label>(className: "ct-preview__folder");
            var detail = row.Q<Label>(className: "ct-preview__detail");
            row.EnableInClassList("ct-preview__row--header", data.Asset == null);
            row.EnableInClassList("ct-preview__row--excluded", data.Excluded);
            if (data.Asset == null)
            {
                row.userData = null;
                row.tooltip = null;
                icon.image = data.Type?.Script != null ? AssetPreview.GetMiniThumbnail(data.Type.Value.Script) : null;
                name.text = data.Header;
                mode.text = data.Type != null ? data.Type.Value.Mode.ToString() : string.Empty;
                mode.EnableInClassList("ct-hidden", data.Type == null);
                folder.text = string.Empty;
                detail.text = data.Count.ToString();
                return;
            }

            row.userData = data.Asset.Path;
            icon.image = AssetDatabase.GetCachedIcon(data.Asset.Path);
            name.text = System.IO.Path.GetFileNameWithoutExtension(data.Asset.Path);
            mode.EnableInClassList("ct-hidden", true);
            folder.text = System.IO.Path.GetDirectoryName(data.Asset.Path)?.Replace('\\', '/');
            detail.text = !data.Excluded && m_Keys.TryGetValue(data.Asset.Path, out string key) ? $"key: {key ?? "none"}" : string.Empty;
            IReadOnlyList<string> why = data.Excluded ? data.Asset.ExcludedBy : data.Asset.Reasons;
            row.tooltip = $"{data.Asset.Path}\n" + (data.Excluded ? "Excluded by " : "Found by ") + string.Join("; ", why) + "\nClick to find it, double-click to select it.";
        }
    }
}
