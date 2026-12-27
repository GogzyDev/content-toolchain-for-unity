using System;
using System.Collections.Generic;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Starts content in editor Play mode the way a player does, before the first scene's <c>Awake</c>: with project
    /// content it only marks startup ready; with built content it registers each chosen profile's last build for the
    /// editor's platform (and the scan folders, if chosen), honouring the project's startup mode. Everything is
    /// unregistered when Play mode ends, since with domain reload off nothing else would.
    /// </summary>
    internal static partial class PlayModeStartup
    {
        private const string k_OverrideKey = "ContentToolchain.PlayModeDirectories";
        private const string k_OverrideScanKey = "ContentToolchain.PlayModeScanFolders";

        /// <summary>The build target whose content the editor loads: its own desktop platform.</summary>
        public static BuildTarget EditorTarget => Application.platform switch
        {
            RuntimePlatform.WindowsEditor => BuildTarget.StandaloneWindows64,
            RuntimePlatform.OSXEditor => BuildTarget.StandaloneOSX,
            _ => BuildTarget.StandaloneLinux64,
        };

        /// <summary>
        /// Makes the next Play mode sessions register exactly <paramref name="directories"/>, as shipped directories, and
        /// then the directories in <paramref name="scanFolders"/>, whatever the user's settings say; for tests. Lasts until
        /// <see cref="ClearOverride"/> or the editor closes.
        /// </summary>
        internal static void SetOverride(IEnumerable<string> directories, IEnumerable<string> scanFolders = null)
        {
            // An empty override reads as none (see Plan), so it needs at least one directory.
            SessionState.SetString(k_OverrideKey, string.Join("\n", directories));
            SessionState.SetString(k_OverrideScanKey, string.Join("\n", scanFolders ?? new string[0]));
        }

        internal static void ClearOverride()
        {
            SessionState.EraseString(k_OverrideKey);
            SessionState.EraseString(k_OverrideScanKey);
        }

        /// <summary>The profiles with no content build for the editor's platform in their output folder.</summary>
        public static List<ContentProfile> MissingBuilds(IEnumerable<ContentProfile> profiles)
        {
            var missing = new List<ContentProfile>();
            foreach (ContentProfile profile in profiles)
            {
                string output = ContentOutputPath.Resolve(profile, EditorTarget);
                if (output == null || !File.Exists(Path.Combine(output, ContentBuildInfo.FILE_NAME)))
                {
                    missing.Add(profile);
                }
            }

            return missing;
        }

        [OnEnteringPlayMode]
        private static void OnEnteringPlayMode()
        {
            try
            {
                Start();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        [OnExitingPlayMode]
        private static void OnExitingPlayMode()
        {
            ContentDirectories.Reset();
        }

        private static void Start()
        {
            ContentStartupPlan plan = Plan();
            if (plan == null)
            {
                ContentDirectories.BeginProjectContent();
            }
            else
            {
                ContentDirectories.Begin(plan);
            }
        }

        /// <summary>What Play mode registers: the test override, else the user's choice; null for project content.</summary>
        internal static ContentStartupPlan Plan()
        {
            PlayModeContentSettings settings = PlayModeContentSettings.instance;

            // SessionState returns "" for a missing key, whatever the default, so "" means no override.
            string overridden = SessionState.GetString(k_OverrideKey, string.Empty);
            bool hasOverride = overridden.Length > 0;
            if (!hasOverride && settings.Source == PlayModeContentSource.Project)
            {
                return null;
            }

            ContentToolchainSettings project = ContentToolchainSettings.instance;
            var plan = new ContentStartupPlan
            {
                Mode = project.StartupMode,
                Expectation = new ContentCompatibility.Expectation(EditorTarget.ToString(), Application.unityVersion, ContentLayoutHash.Compute(), true, project.Compatibility),
            };

            if (hasOverride)
            {
                foreach (string directory in overridden.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    plan.ShippedDirectories.Add(new ContentStartupPlan.Shipped(directory, null));
                }

                plan.ScanFolders.AddRange(SessionState.GetString(k_OverrideScanKey, string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries));
                return plan;
            }

            foreach (ContentProfile profile in settings.Profiles())
            {
                string output = ContentOutputPath.Resolve(profile, EditorTarget);
                if (MissingBuilds(new[] { profile }).Count > 0)
                {
                    plan.Errors.Add($"Content Toolchain: Play mode uses built content, but the profile '{profile.name}' has no content build for {EditorTarget} in '{ContentOutputPath.ForDisplay(output)}'. Build it (Preferences > Content Toolchain > Build Missing Content), or switch Play mode to project content.");
                }
                else
                {
                    plan.ShippedDirectories.Add(new ContentStartupPlan.Shipped(output, null));
                }
            }

            if (settings.ScanFolders)
            {
                foreach (string folder in project.ScanFolders)
                {
                    plan.ScanFolders.Add(ScanFolders.Resolve(folder, ContentOutputPath.ProjectFolder));
                }
            }

            return plan;
        }
    }
}
