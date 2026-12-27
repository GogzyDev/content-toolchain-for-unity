using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Profile;

namespace ContentToolchain
{
    /// <summary>
    /// Builds started from the editor UI: menu items, buttons and windows. They run after the current UI event, since a
    /// build unloads assets the UI may still be using, and open the Build Report afterwards. Code and the command line
    /// call <see cref="ContentBuilder"/> directly, which opens no windows.
    /// </summary>
    internal static class ContentBuildActions
    {
        public static void Build(ContentProfile profile) => Build(new[] { profile });

        public static void BuildAll() => Build((IReadOnlyList<ContentProfile>)null);

        /// <summary>Builds the content <paramref name="profile"/> links, switching to it first if needed.</summary>
        public static void BuildContentFor(BuildProfile profile)
        {
            if (profile == null)
            {
                EditorUtility.DisplayDialog("Build Player Content", "Players with content build from a build profile asset, and none is active. Create one in File > Build Profiles and activate it.", "OK");
                return;
            }

            EditorApplication.delayCall += () => ContentPlayerBuild.SwitchAndBuildContent(profile);
        }

        /// <summary>
        /// Asks where to build the active profile's player, as the Build button does, then builds it with its content:
        /// the way to build players with content when the Build button can't be extended.
        /// </summary>
        public static void BuildPlayer()
        {
            BuildPlayerOptions options;
            try
            {
                options = BuildPlayerWindow.DefaultBuildMethods.GetBuildPlayerOptions(new BuildPlayerOptions());
            }
            catch (BuildPlayerWindow.BuildMethodException)
            {
                return; // Cancelled, or Unity already said why.
            }

            ContentPlayerBuildResult result = ContentPlayerBuild.BuildPlayer(new BuildPlayerWithProfileOptions
            {
                buildProfile = BuildProfile.GetActiveBuildProfile(),
                locationPathName = options.locationPathName,
                options = options.options,
            });

            if (result.Content != null)
            {
                BuildReportWindow.Open(result.Content);
            }
        }

        // Null builds every profile.
        public static void Build(IReadOnlyList<ContentProfile> profiles)
        {
            EditorApplication.delayCall += () =>
            {
                ContentBuildResult result = profiles == null ? ContentBuilder.BuildAll() : ContentBuilder.Build(profiles);
                BuildReportWindow.Open(result);
            };
        }
    }
}
