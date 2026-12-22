using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Player builds with their content. Unity runs one build at a time, so the content a build profile links with a
    /// Build mode is built right before the player: by the Build button (<see cref="HandlesBuildButton"/>), by
    /// <see cref="BuildPlayer"/> in build scripts, or by another package's build handler calling
    /// <see cref="BuildContentFor"/>. A player build that skipped this step fails with a message saying how to fix it.
    /// </summary>
    /// <remarks>
    /// Content is serialized with the scripts the editor has compiled, so it's only built for the active build profile
    /// once its scripts are compiled. To build for another profile, activate it first: in the editor
    /// <see cref="SwitchAndBuildContent"/> does it and waits for the scripts; in batchmode Unity's
    /// <c>-activeBuildProfile</c> argument does.
    /// </remarks>
    public static partial class ContentPlayerBuild
    {
        private const string k_SwitchKey = "ContentToolchain.SwitchAndBuild";

        private static BuildProfile s_Prepared;

        /// <summary>
        /// Whether the package builds content when the Build button is used. False when Unity's build handler couldn't be
        /// wrapped; then build with <see cref="BuildPlayer"/> or the menu, or call <see cref="BuildContentFor"/> from your
        /// own handler.
        /// </summary>
        internal static bool HandlesBuildButton => BuildButtonHandler.IsInstalled;

        /// <summary>
        /// Builds the content <paramref name="profile"/> links with a Build mode, checked together with everything it
        /// ships, for the player build that follows. <paramref name="profile"/> must be the active build profile with
        /// its scripts compiled. Returns null when the profile builds no content.
        /// </summary>
        public static ContentBuildResult BuildContentFor(BuildProfile profile, ContentBuildOptions options = null)
        {
            s_Prepared = null;
            string refusal = Refusal(profile);
            if (refusal != null)
            {
                return ContentBuilder.Refuse(refusal);
            }

            ContentPlayerLink link = ContentPlayerLink.Of(profile);
            List<ContentProfile> built = link != null ? link.Built.ToList() : new List<ContentProfile>();
            if (built.Count == 0)
            {
                s_Prepared = profile;
                return null;
            }

            options ??= new ContentBuildOptions();
            options.ShippedWith = link.Profiles.Select(e => e.Profile).ToList();
            ContentBuildResult result = ContentBuilder.Build(built, options);
            if (result.Succeeded)
            {
                s_Prepared = profile;
            }

            return result;
        }

        /// <summary>
        /// Builds the content of <paramref name="options"/>' build profile (the active one when it's null), then the
        /// player. The profile must be the active one: Unity would activate another for the player, but the editor's
        /// scripts, which content is serialized with, only recompile after the build.
        /// </summary>
        public static ContentPlayerBuildResult BuildPlayer(BuildPlayerWithProfileOptions options)
        {
            BuildProfile active = BuildProfile.GetActiveBuildProfile();
            options.buildProfile ??= active;
            if (options.buildProfile == null || options.buildProfile != active)
            {
                string problem = options.buildProfile == null
                    ? "Content Toolchain: players with content build from a build profile asset, and none is active. Create one in File > Build Profiles and activate it."
                    : $"Content Toolchain: the build profile '{options.buildProfile.name}' isn't the active one. Activate it first (BuildProfile.SetActiveBuildProfile, or -activeBuildProfile in batchmode) and wait for the scripts to compile, so its content is built with its scripting defines.";
                Debug.LogError(problem);
                return new ContentPlayerBuildResult(null, null, problem);
            }

            try
            {
                ContentBuildResult content = BuildContentFor(options.buildProfile);
                if (content != null && !content.Succeeded)
                {
                    return new ContentPlayerBuildResult(content, null);
                }

                return new ContentPlayerBuildResult(content, BuildPipeline.BuildPlayer(options));
            }
            finally
            {
                s_Prepared = null;
            }
        }

        /// <summary>
        /// Builds the content of <paramref name="profile"/> without a player. When it isn't the active profile, it's
        /// activated first (after asking, in the editor), and the content builds once its scripts have compiled, which
        /// can take a domain reload. The previously active profile stays switched away from, as with Unity's own switch.
        /// </summary>
        internal static void SwitchAndBuildContent(BuildProfile profile)
        {
            if (profile == null)
            {
                return;
            }

            if (BuildProfile.GetActiveBuildProfile() != profile)
            {
                if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Switch and Build Content", $"Building content for '{profile.name}' makes it the active build profile first, so the content is built with its scripts. Switching can reimport assets and recompile scripts.", "Switch and Build", "Cancel"))
                {
                    return;
                }

                BuildProfile.SetActiveBuildProfile(profile);
            }

            SessionState.SetString(k_SwitchKey, AssetDatabase.GetAssetPath(profile));
            WaitForScripts();
        }

        /// <summary>Consumes the mark <see cref="BuildContentFor"/> left: true when content was built for <paramref name="profile"/> just now.</summary>
        internal static bool TakePrepared(BuildProfile profile)
        {
            bool prepared = s_Prepared != null && s_Prepared == profile;
            s_Prepared = null;
            return prepared;
        }

        internal static string Refusal(BuildProfile profile)
        {
            if (profile == null || !AssetDatabase.Contains(profile))
            {
                return "players with content build from a build profile asset. Create one in File > Build Profiles and activate it.";
            }

            if (BuildProfile.GetActiveBuildProfile() != profile)
            {
                return $"the build profile '{profile.name}' isn't the active one, and content is built with the active profile's scripts. Activate it and build again, or use Switch and Build Content.";
            }

            return null;
        }

        // A switch reloads scripts when the defines change; the session key carries the request across that reload.
        [OnCodeLoaded]
        private static void WaitForScripts()
        {
            EditorApplication.update -= BuildWhenCompiled;
            if (!string.IsNullOrEmpty(SessionState.GetString(k_SwitchKey, null)))
            {
                EditorApplication.update += BuildWhenCompiled;
            }
        }

        [OnCodeUnloading]
        private static void StopWaiting()
        {
            EditorApplication.update -= BuildWhenCompiled;
        }

        private static void BuildWhenCompiled()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || !ScriptingDefines.AreCompiled)
            {
                return;
            }

            EditorApplication.update -= BuildWhenCompiled;
            string path = SessionState.GetString(k_SwitchKey, null);
            SessionState.EraseString(k_SwitchKey);
            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
            if (profile == null || BuildProfile.GetActiveBuildProfile() != profile)
            {
                Debug.LogWarning($"Content Toolchain: Switch and Build Content stopped, because '{path}' is no longer the active build profile.");
                return;
            }

            ContentBuildResult result = BuildContentFor(profile);
            s_Prepared = null;
            if (result == null)
            {
                Debug.Log($"Content Toolchain: the build profile '{profile.name}' links no content to build.");
            }
        }
    }
}
