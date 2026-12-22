using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.TestTools;

[assembly: TestPlayerBuildModifier(typeof(ContentToolchain.Tests.TestPlayerProfile))]

namespace ContentToolchain.Tests
{
    /// <summary>
    /// Builds the test player from one of the project's committed build profiles (Linux Mono or IL2CPP), the way a game
    /// builds its players: the profile is activated, its linked content is built, and the player ships it. Runs are
    /// repeatable and never change player settings. A run picks the profile by storing its asset path in
    /// <see cref="KEY"/>; without it the Test Framework builds as usual. The player goes to
    /// <c>Builds/TestPlayers/&lt;profile&gt;</c>, where the profiles' scan folder finds the separately built DLC. The
    /// previously active profile is restored after the build.
    /// </summary>
    internal sealed class TestPlayerProfile : ITestPlayerBuildModifier, IPostprocessBuildWithReport
    {
        /// <summary>The SessionState key holding the build profile's asset path.</summary>
        public const string KEY = "ContentToolchain.TestPlayerProfile";

        private static BuildProfile s_PreviouslyActive;
        private static bool s_RestorePending;

        public int callbackOrder => 0;

        public BuildPlayerOptions ModifyOptions(BuildPlayerOptions playerOptions)
        {
            return playerOptions;
        }

        BuildPlayerWithProfileOptions ITestPlayerBuildModifier.ModifyOptions(BuildPlayerWithProfileOptions playerOptions)
        {
            string path = SessionState.GetString(KEY, null);
            if (string.IsNullOrEmpty(path))
            {
                return playerOptions;
            }

            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
            s_PreviouslyActive = BuildProfile.GetActiveBuildProfile();
            s_RestorePending = true;
            // The test profiles share their scripting defines, so switching between them needs no recompilation.
            BuildProfile.SetActiveBuildProfile(profile);
            ContentBuildResult content = ContentPlayerBuild.BuildContentFor(profile);
            if (content != null && !content.Succeeded)
            {
                throw new InvalidOperationException($"The content of the test build profile '{profile.name}' wasn't built; the console says why.");
            }

            playerOptions.buildProfile = profile;
            playerOptions.locationPathName = $"Builds/TestPlayers/{profile.name}/Player{System.IO.Path.GetExtension(playerOptions.locationPathName)}";
            return playerOptions;
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            if (s_RestorePending)
            {
                // The profile stays active until the build ends, after this callback: restore on the next editor update.
                EditorApplication.delayCall += RestoreActiveProfile;
            }
        }

        private static void RestoreActiveProfile()
        {
            s_RestorePending = false;
            if (BuildProfile.GetActiveBuildProfile() != s_PreviouslyActive)
            {
                BuildProfile.SetActiveBuildProfile(s_PreviouslyActive);
            }

            s_PreviouslyActive = null;
        }
    }
}
