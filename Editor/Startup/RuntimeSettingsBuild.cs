using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>
    /// Gives every player build the Content Toolchain settings and the list of content directories it ships: a
    /// <see cref="ContentRuntimeSettings"/> asset, generated before the build and preloaded for that build only, so the
    /// player starts its content before the first scene. Shipped directories are refused here, at build time, when they
    /// were built for another target or Unity version. They're the ones copied into the project's StreamingAssets content
    /// folder by hand and those the build profile ships (<see cref="PlayerContentShipping"/>); the build profile can
    /// override the scan folders and Content Compatibility. The project's own preloaded assets are restored afterwards,
    /// also when the build fails.
    /// </summary>
    internal sealed class RuntimeSettingsBuild : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private const string k_AssetName = "ContentRuntimeSettings";

        private static Object[] s_PreviousPreloaded;

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            Restore();
            BuildTarget target = report.summary.platform;
            ContentToolchainSettings settings = ContentToolchainSettings.instance;
            BuildProfile profile = BuildProfile.GetActiveBuildProfile();
            ContentCompatibilityMode compatibility = ContentPlayerLink.CompatibilityFor(profile);
            string handCopied = Path.Combine(Application.streamingAssetsPath, settings.StreamingAssetsFolder);
            IEnumerable<string> directories = Directory.Exists(handCopied) ? Directory.GetDirectories(handCopied) : Enumerable.Empty<string>();
            List<ContentRuntimeSettings.ShippedDirectory> shipped = FindShipped(directories.Select(d => (Path.GetFileName(d), d)).Concat(PlayerContentShipping.Current.Select(s => (s.BuildName, s.Folder))), target, compatibility);

            ContentRuntimeSettings runtime = ScriptableObject.CreateInstance<ContentRuntimeSettings>();
            runtime.name = k_AssetName;
            runtime.Initialize(settings.StreamingAssetsFolder, settings.StartupMode, compatibility, ContentPlayerLink.ScanFoldersFor(profile), shipped, target.ToString(), ContentLayoutHash.Compute());
            GeneratedAssets.Save(new Object[] { runtime });

            s_PreviousPreloaded = PlayerSettings.GetPreloadedAssets();
            PlayerSettings.SetPreloadedAssets(s_PreviousPreloaded.Where(a => a != null).Append(runtime).ToArray());

            // A failed build skips OnPostprocessBuild; the first editor update after the build restores in any case.
            EditorApplication.delayCall += Restore;
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            Restore();
        }

        /// <summary>
        /// The content directories among <paramref name="directories"/> (their name under the player's StreamingAssets
        /// content folder, and where they are now), by name; throws when one doesn't fit the build, and warns about
        /// those <paramref name="compatibility"/> lets through. Folders without build info are skipped.
        /// </summary>
        internal static List<ContentRuntimeSettings.ShippedDirectory> FindShipped(IEnumerable<(string Name, string Folder)> directories, BuildTarget target, ContentCompatibilityMode compatibility)
        {
            var shipped = new List<ContentRuntimeSettings.ShippedDirectory>();
            var problems = new List<string>();
            foreach ((string name, string directory) in directories.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
            {
                string file = Path.Combine(directory, ContentBuildInfo.FILE_NAME);
                if (!File.Exists(file))
                {
                    continue;
                }

                string json = File.ReadAllText(file);
                ContentBuildInfo info = ContentBuildInfo.FromJson(json);
                var expectation = new ContentCompatibility.Expectation(target.ToString(), Application.unityVersion, ContentLayoutHash.Compute(), false, compatibility);
                string warning = null;
                string problem = info == null ? $"its {ContentBuildInfo.FILE_NAME} can't be read. Rebuild it." : ContentCompatibility.Check(info, expectation, out warning);
                if (warning != null)
                {
                    Debug.LogWarning($"Content Toolchain: the player ships '{ContentOutputPath.ForDisplay(directory)}', which will be {warning}");
                }

                if (problem != null)
                {
                    problems.Add($"'{ContentOutputPath.ForDisplay(directory)}': {problem}");
                    continue;
                }

                shipped.Add(new ContentRuntimeSettings.ShippedDirectory { relativePath = name, buildInfoJson = json, files = ListFiles(directory) });
            }

            if (problems.Count > 0)
            {
                throw new BuildFailedException("Content Toolchain: the player would ship content directories it can't load:\n  " + string.Join("\n  ", problems));
            }

            return shipped;
        }

        // The directory's files but its build info, which the download writes last (see ShippedDownload).
        private static List<ContentRuntimeSettings.ShippedFile> ListFiles(string directory)
        {
            return Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(directory, file).Replace('\\', '/'))
                .Where(path => path != ContentBuildInfo.FILE_NAME)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => new ContentRuntimeSettings.ShippedFile { path = path, size = new FileInfo(Path.Combine(directory, path)).Length })
                .ToList();
        }

        /// <summary>Puts the project's preloaded assets back and deletes the generated settings.</summary>
        internal static void Restore()
        {
            EditorApplication.delayCall -= Restore;
            if (s_PreviousPreloaded != null)
            {
                PlayerSettings.SetPreloadedAssets(s_PreviousPreloaded.Where(a => a != null && !(a is ContentRuntimeSettings)).ToArray());
                s_PreviousPreloaded = null;
                GeneratedAssets.Delete();
                // Unity saved the settings with the generated asset during the build; save them again without it.
                AssetDatabase.SaveAssets();
            }
        }
    }
}
