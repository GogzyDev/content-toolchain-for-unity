using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// The batchmode entry point for players with content, for CI:
    /// <c>Unity -batchmode -projectPath . -activeBuildProfile "Assets/Settings/Build Profiles/Linux.asset" -executeMethod ContentToolchain.ContentPlayerBuildCommandLine.Build -buildLocation Builds/Linux/Game.x86_64</c>.
    /// It builds the active build profile's content, then its player, and exits Unity with the
    /// <see cref="ContentBuildCommandLine"/> exit codes.
    /// </summary>
    /// <remarks>
    /// Unity's own <c>-activeBuildProfile</c> picks the build profile before scripts compile, so its content is built
    /// with its scripting defines; one run builds one profile. <c>-buildLocation &lt;path&gt;</c> is where the player goes
    /// (required); <c>-warningsAsErrors</c> fails on content build warnings too. Other arguments are Unity's and are
    /// ignored.
    /// </remarks>
    public static class ContentPlayerBuildCommandLine
    {
        /// <summary>
        /// Builds the active build profile's content and player with the options on Unity's command line. In batchmode it
        /// then exits Unity with the exit code; in the editor it only logs the result.
        /// </summary>
        public static void Build()
        {
            int exitCode = Run(Environment.GetCommandLineArgs());
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(exitCode);
            }
        }

        internal static int Run(IReadOnlyList<string> args)
        {
            string location = null;
            bool warningsAsErrors = false;
            for (int i = 0; i < args.Count; i++)
            {
                switch (args[i])
                {
                    case "-buildLocation" when i + 1 < args.Count && !args[i + 1].StartsWith("-", StringComparison.Ordinal):
                        location = args[++i];
                        break;
                    case "-warningsAsErrors":
                        warningsAsErrors = true;
                        break;
                }
            }

            if (location == null)
            {
                Debug.LogError("Content Toolchain: -buildLocation needs a value: where to build the player, such as Builds/Linux/Game.x86_64.");
                return ContentBuildCommandLine.EXIT_USAGE;
            }

            BuildProfile profile = BuildProfile.GetActiveBuildProfile();
            if (profile == null)
            {
                Debug.LogError("Content Toolchain: no build profile is active. Pass Unity's -activeBuildProfile with the build profile's asset path.");
                return ContentBuildCommandLine.EXIT_USAGE;
            }

            ContentPlayerBuildResult result = ContentPlayerBuild.BuildPlayer(new BuildPlayerWithProfileOptions { buildProfile = profile, locationPathName = location });
            bool contentWarnings = warningsAsErrors && result.Content != null && result.Content.Warnings > 0;
            Debug.Log($"Content Toolchain: the player of '{profile.name}' {(result.Succeeded ? "was built" : "wasn't built")} to {location}" +
                $"{(result.Player != null ? $" ({result.Player.summary.result})" : string.Empty)}.");
            return result.Succeeded && !contentWarnings ? ContentBuildCommandLine.EXIT_SUCCEEDED : ContentBuildCommandLine.EXIT_FAILED;
        }
    }
}
