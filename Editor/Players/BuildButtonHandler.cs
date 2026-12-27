using System;
using System.Reflection;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Builds a player's content when the Build button is used. Unity keeps one build handler for every Build button
    /// (the Build Profiles window, Build And Run, Android patch builds), so this one chains: it runs the content step,
    /// then the handler that was there before it, or Unity's default. Another package replacing it later is wrapped
    /// again (a few times per reload), a cycle between two such packages builds once, and the previous handler is put
    /// back when scripts unload. When Unity's handler field can't be read, nothing is touched and players are built with
    /// <see cref="ContentPlayerBuild.BuildPlayer"/> instead; the player build check still catches a skipped content step.
    /// </summary>
    internal static partial class BuildButtonHandler
    {
        private const int k_MaxRewraps = 3;

        private static readonly Action<BuildPlayerOptions> s_Handler = OnBuild;
        private static FieldInfo s_Field;
        private static Action<BuildPlayerOptions> s_Previous;
        private static bool s_Building;
        private static int s_Rewraps;

        /// <summary>True when the Build button builds content first.</summary>
        public static bool IsInstalled { get; private set; }

        [OnCodeLoaded]
        private static void Install()
        {
            s_Field = typeof(BuildPlayerWindow).GetField("buildPlayerHandler", BindingFlags.Static | BindingFlags.NonPublic);
            if (s_Field == null || s_Field.FieldType != typeof(Action<BuildPlayerOptions>))
            {
                Debug.LogWarning("Content Toolchain: this Unity version's Build button can't be extended, so it builds players without their content step. Build players with content with the Build Player button in the build profile's Content section, or ContentPlayerBuild.BuildPlayer in scripts.");
                return;
            }

            Wrap();
            IsInstalled = true;
            s_Rewraps = 0;
            EditorApplication.update += KeepWrapped;
        }

        [OnCodeUnloading]
        private static void Uninstall()
        {
            EditorApplication.update -= KeepWrapped;
            if (IsInstalled && ReferenceEquals(s_Field.GetValue(null), s_Handler))
            {
                s_Field.SetValue(null, s_Previous);
            }

            IsInstalled = false;
            s_Previous = null;
        }

        private static void Wrap()
        {
            var current = (Action<BuildPlayerOptions>)s_Field.GetValue(null);
            if (ReferenceEquals(current, s_Handler))
            {
                return;
            }

            s_Previous = current;
            // RegisterBuildPlayerHandler warns whenever it replaces a handler, so an existing one is wrapped directly.
            if (current == null)
            {
                BuildPlayerWindow.RegisterBuildPlayerHandler(s_Handler);
            }
            else
            {
                s_Field.SetValue(null, s_Handler);
            }
        }

        // Package load order is undefined, so a package registering its handler after this one is wrapped again.
        private static void KeepWrapped()
        {
            if (ReferenceEquals(s_Field.GetValue(null), s_Handler))
            {
                return;
            }

            if (++s_Rewraps > k_MaxRewraps)
            {
                EditorApplication.update -= KeepWrapped;
                IsInstalled = false;
                Debug.LogWarning("Content Toolchain: another package keeps replacing the Build button's handler, so the Build button no longer builds content first. Build players with content with the Build Player button in the build profile's Content section, or have that package call ContentPlayerBuild.BuildContentFor.");
                return;
            }

            Wrap();
        }

        private static void OnBuild(BuildPlayerOptions options)
        {
            // Two cooperative handlers wrapping each other would loop; the second call goes straight to the build.
            if (s_Building)
            {
                BuildPlayer(options);
                return;
            }

            s_Building = true;
            try
            {
                // Classic platforms and profiles without linked content build as usual.
                BuildProfile profile = BuildProfile.GetActiveBuildProfile();
                ContentPlayerLink link = ContentPlayerLink.Of(profile);
                ContentBuildResult content = link != null && link.Profiles.Count > 0 ? ContentPlayerBuild.BuildContentFor(profile) : null;
                if (content != null && !content.Succeeded)
                {
                    throw new BuildPlayerWindow.BuildMethodException("The player's content wasn't built; the console says why.");
                }

                BuildPlayer(options);
            }
            finally
            {
                s_Building = false;
            }
        }

        private static void BuildPlayer(BuildPlayerOptions options)
        {
            if (s_Previous != null)
            {
                s_Previous(options);
            }
            else
            {
                BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options);
            }
        }
    }
}
