using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// Shows the last content build: each profile's outcome, every problem, and the assets that ship twice, before and
    /// after building. It reads <see cref="ContentBuilder.LastResult"/>, so it shows the last build after a restart too.
    /// A working version; its design is redone with the rest of the UI.
    /// </summary>
    internal sealed class BuildReportWindow : EditorWindow
    {
        private ScrollView m_Content;

        public static void Open(ContentBuildResult result = null)
        {
            var window = GetWindow<BuildReportWindow>("Content Build Report");
            window.minSize = new Vector2(420, 240);
            window.Show(result ?? ContentBuilder.LastResult);
        }

        private void CreateGUI()
        {
            PackageStyles.Add(rootVisualElement, "Common", "Windows");
            m_Content = new ScrollView().WithClass("ct-report");
            rootVisualElement.Add(m_Content);
            Show(ContentBuilder.LastResult);
        }

        private void Show(ContentBuildResult result)
        {
            if (m_Content == null)
            {
                return;
            }

            m_Content.Clear();
            if (result == null)
            {
                m_Content.Add(new Label("No content has been built yet.").WithClass("ct-window__empty"));
                return;
            }

            m_Content.Add(new Label(result.Message).WithClass("ct-report__title"));
            m_Content.Add(new Label($"{result.BuildTarget}, {result.FinishedAt:g}, {result.Duration.TotalSeconds:0.0} s. {result.Errors} error(s), {result.Warnings} warning(s).").WithClass("ct-report__subtitle"));

            AddSection("Profiles");
            foreach (ProfileBuildResult profile in result.Profiles)
            {
                var row = new VisualElement().WithClass("ct-report__profile");
                row.Add(new Label(profile.ProfileName).WithClass("ct-report__profile-name"));
                row.Add(new Label(profile.Succeeded ? $"{profile.Roots.Count} root(s), {profile.Assets.Count} asset(s), {EditorUtility.FormatBytes(profile.Size)}, {profile.Duration.TotalSeconds:0.0} s" : profile.Message)
                    .WithClass("ct-report__profile-detail"));
                if (profile.Succeeded && Directory.Exists(profile.OutputFolder))
                {
                    string folder = profile.OutputFolder;
                    row.Add(new Button(() => EditorUtility.RevealInFinder(folder)) { text = "Show Output" });
                }

                m_Content.Add(row);
            }

            if (result.Profiles.Count == 0)
            {
                m_Content.Add(new Label("No profile was built.").WithClass("ct-window__empty"));
            }

            if (result.Problems.Count > 0)
            {
                AddSection("Problems");
                foreach (ContentBuildProblem problem in result.Problems.OrderByDescending(p => p.Severity))
                {
                    m_Content.Add(new HelpBox(problem.ToString(), problem.Severity == CheckSeverity.Error ? HelpBoxMessageType.Error : HelpBoxMessageType.Warning).WithClass("ct-issue"));
                }
            }

            AddDuplicates(result.PredictedDuplicates, result.PredictionExact ? "Predicted before building" : "Predicted before building (approximate)");
            AddDuplicates(result.Duplicates, "In the built directories");
        }

        private void AddDuplicates(IReadOnlyList<ContentDuplicate> duplicates, string title)
        {
            AddSection($"Assets in more than one directory: {title.ToLowerInvariant()} ({duplicates.Count})");
            if (duplicates.Count == 0)
            {
                m_Content.Add(new Label("None.").WithClass("ct-window__empty"));
                return;
            }

            foreach (ContentDuplicate duplicate in duplicates.OrderBy(d => d.IsPackageAsset).ThenBy(d => d.AssetPath))
            {
                var label = new Label(duplicate.ToString()).WithClass("ct-report__duplicate");
                label.EnableInClassList("ct-report__duplicate--package", duplicate.IsPackageAsset);
                string path = duplicate.AssetPath;
                label.RegisterCallback<ClickEvent>(_ => EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(path)));
                m_Content.Add(label);
            }
        }

        private void AddSection(string title)
        {
            m_Content.Add(new Label(title).WithClass("ct-section__title").WithClass("ct-report__section"));
        }
    }
}
