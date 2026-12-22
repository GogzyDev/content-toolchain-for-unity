using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// The content profile inspector: its fields, building it, the check results, and a preview of what it would ship,
    /// grouped by content type with the reason each asset was found. Discovery touches the AssetDatabase, so it reruns at most
    /// once per editor frame after a change.
    /// </summary>
    [CustomEditor(typeof(ContentProfile))]
    internal sealed class ContentProfileEditor : UnityEditor.Editor
    {
        /// <summary>One row of the preview: a group header or an asset.</summary>
        private readonly struct PreviewRow
        {
            public readonly string Header;
            public readonly DiscoveredAsset Asset;
            public readonly bool Excluded;

            public PreviewRow(string header, DiscoveredAsset asset, bool excluded)
            {
                Header = header;
                Asset = asset;
                Excluded = excluded;
            }
        }

        private Label m_ResolvedOutput;
        private PropertyField m_UseArchive;
        private Button m_ShowOutput;
        private string m_OutputFolder;
        private VisualElement m_Issues;
        private Label m_Summary;
        private ListView m_Preview;
        private readonly List<PreviewRow> m_Rows = new List<PreviewRow>();
        private bool m_RefreshQueued;
        private readonly Dictionary<string, string> m_Keys = new Dictionary<string, string>();

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement().WithClass("ct-profile");
            PackageStyles.Add(root, "Common", "ContentProfile");

            root.Add(new PropertyField(serializedObject.FindProperty("m_BuildName")));

            root.Add(new PropertyField(serializedObject.FindProperty("m_ContentTypes")).WithClass("ct-content-types"));

            root.Add(Section("Include", "The profile takes every asset these rules find."));
            root.Add(new DiscoveryRuleList(serializedObject.FindProperty("m_IncludeRules"), "Add Include Rule"));

            root.Add(Section("Exclude", "Assets these rules find are left out."));
            root.Add(new DiscoveryRuleList(serializedObject.FindProperty("m_ExcludeRules"), "Add Exclude Rule"));

            root.Add(Section("Output", "Where and how the content directory is built."));
            root.Add(new PropertyField(serializedObject.FindProperty("m_OutputPath")));
            m_ResolvedOutput = new Label().WithClass("ct-output__resolved");
            root.Add(m_ResolvedOutput);
            root.Add(new PropertyField(serializedObject.FindProperty("m_Compression")));
            m_UseArchive = new PropertyField(serializedObject.FindProperty("m_UseArchive"));
            root.Add(m_UseArchive);
            root.Add(new PropertyField(serializedObject.FindProperty("m_WriteTypeTrees")));
            var buttons = new VisualElement().WithClass("ct-output__buttons");
            buttons.Add(new Button(() => ContentBuildActions.Build((ContentProfile)target)) { text = "Build" });
            m_ShowOutput = new Button(() => EditorUtility.RevealInFinder(m_OutputFolder)) { text = "Show Output" };
            buttons.Add(m_ShowOutput);
            root.Add(buttons);

            root.Add(Section("Players", "The player build profiles that build this content before themselves or ship it."));
            root.Add(Players((ContentProfile)target));

            root.Add(Section("Checks"));
            m_Issues = new VisualElement().WithClass("ct-issues");
            root.Add(m_Issues);

            root.Add(Section("Preview"));
            m_Summary = new Label().WithClass("ct-preview__summary");
            root.Add(m_Summary);
            m_Preview = new ListView(m_Rows, 20, MakeRow, BindRow)
            {
                selectionType = SelectionType.None,
                virtualizationMethod = CollectionVirtualizationMethod.FixedHeight,
            }.WithClass("ct-preview");
            root.Add(m_Preview);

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
                    players.Add(new Label($"{player.name}: {LinkModeField.Label(mode)}"));
                }

                players.Add(new Label((linked.Count == 0 ? "No player links it. " : string.Empty) + "Link it in a build profile's Content section (File > Build Profiles).").WithClass("ct-section__description"));
                return players;
            }

            List<(BuildProfile Profile, ContentPlayerLink Link)> all = ContentPlayerLink.FindAll();
            if (all.Count == 0)
            {
                players.Add(new Label("The project has no build profile assets. Create one in File > Build Profiles to link content to its players.").WithClass("ct-section__description"));
            }

            foreach ((BuildProfile player, ContentPlayerLink link) in all)
            {
                players.Add(new LinkModeField(player.name, link != null ? link.ModeOf(profile) : null, mode =>
                {
                    if (mode != null || ContentPlayerLink.Of(player) != null)
                    {
                        ContentPlayerLink.GetOrAdd(player).SetMode(profile, mode);
                    }
                }));
            }

            return players;
        }

        private static VisualElement Section(string title, string description = null)
        {
            var section = new VisualElement().WithClass("ct-section");
            section.Add(new Label(title).WithClass("ct-section__title"));
            if (description != null)
            {
                section.Add(new Label(description).WithClass("ct-section__description"));
            }

            return section;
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

            m_OutputFolder = ContentOutputPath.Resolve(profile, EditorUserBuildSettings.activeBuildTarget);
            m_ResolvedOutput.text = m_OutputFolder != null ? $"Builds to {ContentOutputPath.ForDisplay(m_OutputFolder)}" : string.Empty;
            m_UseArchive.EnableInClassList("ct-hidden", profile.Compression != ContentCompression.Uncompressed);
            m_ShowOutput.SetEnabled(m_OutputFolder != null && System.IO.Directory.Exists(m_OutputFolder));

            CheckReport report = ContentChecks.Run(profile);
            ShowIssues(report.Issues);
            m_Keys.Clear();
            foreach (ContentType entry in profile.ContentTypes.Where(t => t.Mode == ContentTypeMode.Indexed && t.Type != null))
            {
                List<string> paths = report.Discoveries[0].Assets.Where(a => a.ContentType.Type == entry.Type).Select(a => a.Path).ToList();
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

            ShowPreview(report.Discoveries[0]);
        }

        private void ShowIssues(IReadOnlyList<CheckIssue> issues)
        {
            m_Issues.Clear();
            if (issues.Count == 0)
            {
                m_Issues.Add(new Label("No problems found.").WithClass("ct-issues__none"));
                return;
            }

            foreach (CheckIssue issue in issues.OrderByDescending(i => i.Severity))
            {
                string message = issue.Message.Length > 0 ? char.ToUpperInvariant(issue.Message[0]) + issue.Message.Substring(1) : issue.Message;
                var box = new HelpBox(message, issue.Severity == CheckSeverity.Error ? HelpBoxMessageType.Error : HelpBoxMessageType.Warning).WithClass("ct-issue");
                if (issue.Context != null && issue.Context != target)
                {
                    box.tooltip = "Click to select the object.";
                    box.RegisterCallback<ClickEvent>(_ => EditorGUIUtility.PingObject(issue.Context));
                }

                m_Issues.Add(box);
            }
        }

        private void ShowPreview(DiscoveryResult discovery)
        {
            m_Rows.Clear();
            int roots = discovery.Assets.Count(a => a.ContentType.Mode == ContentTypeMode.Root);
            int indexed = discovery.Assets.Count - roots;
            m_Summary.text = $"{discovery.Assets.Count} asset(s): {roots} root(s), {indexed} indexed. {discovery.Excluded.Count} excluded.";

            foreach (IGrouping<string, DiscoveredAsset> group in discovery.Assets.GroupBy(GroupName).OrderBy(g => g.Key))
            {
                m_Rows.Add(new PreviewRow($"{group.Key} ({group.Count()})", null, false));
                m_Rows.AddRange(group.Select(asset => new PreviewRow(null, asset, false)));
            }

            if (discovery.Excluded.Count > 0)
            {
                m_Rows.Add(new PreviewRow($"Excluded ({discovery.Excluded.Count})", null, true));
                m_Rows.AddRange(discovery.Excluded.Select(asset => new PreviewRow(null, asset, true)));
            }

            m_Preview.RefreshItems();
        }

        private static string GroupName(DiscoveredAsset asset)
        {
            string type = asset.ContentType.Type != null ? asset.ContentType.Type.Name : "?";
            return $"{type} ({asset.ContentType.Mode})";
        }

        private static VisualElement MakeRow()
        {
            var row = new VisualElement().WithClass("ct-preview__row");
            row.Add(new Label().WithClass("ct-preview__path"));
            row.Add(new Label().WithClass("ct-preview__reasons"));
            row.RegisterCallback<ClickEvent>(_ =>
            {
                if (row.userData is string path)
                {
                    EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path));
                }
            });
            return row;
        }

        private void BindRow(VisualElement row, int index)
        {
            PreviewRow data = m_Rows[index];
            var path = row.Q<Label>(className: "ct-preview__path");
            var reasons = row.Q<Label>(className: "ct-preview__reasons");
            row.EnableInClassList("ct-preview__row--header", data.Asset == null);
            row.EnableInClassList("ct-preview__row--excluded", data.Excluded && data.Asset != null);
            if (data.Asset == null)
            {
                row.userData = null;
                path.text = data.Header;
                reasons.text = string.Empty;
                return;
            }

            row.userData = data.Asset.Path;
            path.text = !data.Excluded && m_Keys.TryGetValue(data.Asset.Path, out string key) ? $"{data.Asset.Path}  (key: {key ?? "none"})" : data.Asset.Path;
            IReadOnlyList<string> why = data.Excluded ? data.Asset.ExcludedBy : data.Asset.Reasons;
            reasons.text = string.Join("; ", why);
            row.tooltip = (data.Excluded ? "Excluded by " : "Found by ") + string.Join("\n", why);
        }
    }
}
