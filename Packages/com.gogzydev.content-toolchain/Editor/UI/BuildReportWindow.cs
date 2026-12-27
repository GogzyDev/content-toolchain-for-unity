using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// Shows the last content build: its outcome at the top, then folding sections with a table of the profiles built,
    /// every problem, and the assets that ship in more than one directory. It reads <see cref="ContentBuilder.LastResult"/>,
    /// so it shows the last build after a restart too, and can build the same profiles again.
    /// </summary>
    internal sealed class BuildReportWindow : EditorWindow
    {
        private ScrollView m_Content;
        private ToolbarButton m_Rebuild;
        private ContentBuildResult m_Result;

        public static void Open(ContentBuildResult result = null)
        {
            var window = GetWindow<BuildReportWindow>("Content Build Report");
            window.minSize = new Vector2(420, 240);
            window.Show(result ?? ContentBuilder.LastResult);
        }

        private void CreateGUI()
        {
            titleContent = new GUIContent("Content Build Report", EditorGUIUtility.IconContent("console.infoicon.sml").image);
            PackageStyles.Add(rootVisualElement, "Common", "ContentProfile", "Windows");
            var toolbar = new Toolbar();
            m_Rebuild = new ToolbarButton(Rebuild) { text = "Build Again", tooltip = "Build the same profiles again, for the active build target." };
            toolbar.Add(m_Rebuild);
            toolbar.Add(new ToolbarSpacer { flex = true });
            toolbar.Add(new ToolbarButton(ContentProfilesWindow.Open) { text = "Content Profiles" });
            rootVisualElement.Add(toolbar);
            m_Content = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }.WithClass("ct-report");
            m_Content.contentContainer.AddToClassList("ct-report__content");
            rootVisualElement.Add(m_Content);
            Show(ContentBuilder.LastResult);
        }

        private void Rebuild()
        {
            List<ContentProfile> profiles = m_Result?.Profiles.Select(p => p.Profile).Where(p => p != null).ToList();
            if (profiles != null && profiles.Count > 0)
            {
                ContentBuildActions.Build(profiles);
            }
        }

        private void Show(ContentBuildResult result)
        {
            if (m_Content == null)
            {
                return;
            }

            m_Result = result;
            m_Content.Clear();
            m_Rebuild.SetEnabled(result != null && result.Profiles.Any(p => p.Profile != null));
            if (result == null)
            {
                m_Content.Add(new Label("No content has been built yet. Build from the Content Profiles window.").WithClass("ct-window__empty"));
                return;
            }

            var header = new VisualElement().WithClass("ct-report__header");
            string icon = result.Errors > 0 || !result.Succeeded ? "console.erroricon" : result.Warnings > 0 ? "console.warnicon" : "GreenCheckmark";
            header.Add(new Image { image = EditorGUIUtility.IconContent(icon).image }.WithClass("ct-report__icon"));
            var titles = new VisualElement().WithClass("ct-report__titles");
            titles.Add(new Label(result.Message).WithClass("ct-report__title"));
            string problems = $"{result.Errors} {(result.Errors == 1 ? "error" : "errors")}, {result.Warnings} {(result.Warnings == 1 ? "warning" : "warnings")}";
            titles.Add(new Label($"{result.BuildTarget} · {result.FinishedAt.ToLocalTime():g} · {result.Duration.TotalSeconds:0.0} s · {problems}").WithClass("ct-report__subtitle"));
            header.Add(titles);
            m_Content.Add(header);

            AddProfiles(result);
            AddProblems(result);
            AddDuplicates(result);
        }

        private void AddProfiles(ContentBuildResult result)
        {
            var section = new InspectorSection("Report.Profiles", "Profiles", "Each profile built, with what its content directory holds.") { Badge = result.Profiles.Count.ToString() };
            m_Content.Add(section);
            if (result.Profiles.Count == 0)
            {
                section.Add(new Label("No profile was built.").WithClass("ct-window__empty"));
                return;
            }

            var table = new VisualElement().WithClass("ct-report__table");
            table.Add(Row(true, null, "Profile", "Roots", "Assets", "Size", "Time", null));
            foreach (ProfileBuildResult profile in result.Profiles)
            {
                if (!profile.Succeeded)
                {
                    VisualElement failed = Row(false, "console.erroricon.sml", profile.ProfileName, null, null, null, null, null);
                    failed.Add(new Label(profile.Message).WithClass("ct-report__message"));
                    table.Add(failed);
                    continue;
                }

                string folder = Directory.Exists(profile.OutputFolder) ? profile.OutputFolder : null;
                table.Add(Row(false, "GreenCheckmark", profile.ProfileName, profile.Roots.Count.ToString(), profile.Assets.Count.ToString(), EditorUtility.FormatBytes(profile.Size), $"{profile.Duration.TotalSeconds:0.0} s", folder));
            }

            section.Add(table);
        }

        private static VisualElement Row(bool header, string icon, string name, string roots, string assets, string size, string time, string folder)
        {
            var row = new VisualElement().WithClass("ct-report__row");
            row.EnableInClassList("ct-report__row--header", header);
            var image = new Image().WithClass("ct-report__cell-icon");
            if (icon != null)
            {
                image.image = EditorGUIUtility.IconContent(icon).image;
            }

            row.Add(image);
            row.Add(new Label(name).WithClass("ct-report__cell-name"));
            if (roots == null && !header)
            {
                return row;
            }

            row.Add(new Label(roots).WithClass("ct-report__cell"));
            row.Add(new Label(assets).WithClass("ct-report__cell"));
            row.Add(new Label(size).WithClass("ct-report__cell").WithClass("ct-report__cell--wide"));
            row.Add(new Label(time).WithClass("ct-report__cell"));
            var show = new Button(() => EditorUtility.RevealInFinder(folder)) { tooltip = folder != null ? $"Show {ContentOutputPath.ForDisplay(folder)}" : null }.WithClass("ct-icon-button");
            if (folder != null)
            {
                show.iconImage = Background.FromTexture2D((Texture2D)EditorGUIUtility.IconContent("FolderOpened Icon").image);
            }

            show.SetEnabled(folder != null);
            show.EnableInClassList("ct-report__invisible", header || folder == null);
            row.Add(show);
            return row;
        }

        private void AddProblems(ContentBuildResult result)
        {
            if (result.Problems.Count == 0)
            {
                return;
            }

            var section = new InspectorSection("Report.Problems", "Problems", "Errors stop a profile from building; warnings don't.") { Badge = result.Problems.Count.ToString() };
            foreach (ContentBuildProblem problem in result.Problems.OrderByDescending(p => p.Severity))
            {
                var box = new HelpBox(problem.ToString(), problem.Severity == CheckSeverity.Error ? HelpBoxMessageType.Error : HelpBoxMessageType.Warning).WithClass("ct-issue");
                ContentProfile profile = problem.Profile;
                if (profile != null)
                {
                    box.tooltip = "Click to find the profile.";
                    box.RegisterCallback<ClickEvent>(_ => EditorGUIUtility.PingObject(profile));
                }

                section.Add(box);
            }

            m_Content.Add(section);
        }

        // The built directories' duplicates when the build got that far, otherwise the prediction; the prediction says
        // which asset pulled each one in.
        private void AddDuplicates(ContentBuildResult result)
        {
            bool built = result.Profiles.Any(p => p.Succeeded);
            IReadOnlyList<ContentDuplicate> duplicates = built ? result.Duplicates : result.PredictedDuplicates;
            if (duplicates.Count == 0)
            {
                return;
            }

            Dictionary<string, ContentDuplicate> predicted = result.PredictedDuplicates.GroupBy(d => d.AssetPath).ToDictionary(g => g.Key, g => g.First());
            string tooltip = "Assets copied into each of these content directories. Move them into one directory, or reference them with Loadable from the others."
                + (built ? string.Empty : result.PredictionExact ? " Predicted before building." : " Predicted before building, approximately.");
            var section = new InspectorSection("Report.Duplicates", "Assets in More Than One Directory", tooltip) { Badge = duplicates.Count.ToString() };
            foreach (ContentDuplicate duplicate in duplicates.OrderBy(d => d.IsPackageAsset).ThenBy(d => d.AssetPath))
            {
                var row = new VisualElement().WithClass("ct-report__duplicate");
                row.EnableInClassList("ct-report__duplicate--package", duplicate.IsPackageAsset);
                row.Add(new Image { image = AssetDatabase.GetCachedIcon(duplicate.AssetPath) }.WithClass("ct-report__cell-icon"));
                row.Add(new Label(duplicate.AssetPath).WithClass("ct-report__duplicate-path"));
                foreach (string buildName in duplicate.BuildNames)
                {
                    row.Add(new Label(buildName).WithClass("ct-report__chip"));
                }

                ContentDuplicate why = predicted.TryGetValue(duplicate.AssetPath, out ContentDuplicate p) ? p : duplicate;
                row.tooltip = why.ToString() + "\nClick to find the asset.";
                string path = duplicate.AssetPath;
                row.RegisterCallback<ClickEvent>(_ => EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path)));
                section.Add(row);
            }

            m_Content.Add(section);
        }
    }
}
