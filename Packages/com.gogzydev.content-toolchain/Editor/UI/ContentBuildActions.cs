using System.Collections.Generic;
using UnityEditor;

namespace ContentToolchain
{
    /// <summary>
    /// Builds started from the editor UI: menu items, buttons and windows. They run after the current UI event, since a
    /// build unloads assets the UI may still be using, and open the Build Report afterwards. Code and the command line
    /// call <see cref="ContentBuilder"/> directly, which opens no windows.
    /// </summary>
    internal static class ContentBuildActions
    {
        private const string k_Menu = "Tools/Content Toolchain/";

        [MenuItem(k_Menu + "Build All Content", priority = 100)]
        private static void BuildAllMenu() => BuildAll();

        [MenuItem(k_Menu + "Content Profiles", priority = 0)]
        private static void OpenProfilesMenu() => ContentProfilesWindow.Open();

        [MenuItem(k_Menu + "Build Report", priority = 1)]
        private static void OpenReportMenu() => BuildReportWindow.Open();

        public static void Build(ContentProfile profile) => Build(new[] { profile });

        public static void BuildAll() => Build((IReadOnlyList<ContentProfile>)null);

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
