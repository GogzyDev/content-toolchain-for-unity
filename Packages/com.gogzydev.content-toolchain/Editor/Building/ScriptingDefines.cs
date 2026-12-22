using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;

namespace ContentToolchain
{
    /// <summary>
    /// The project's own scripting defines (player settings and the active build profile's), which can add or remove
    /// serialized fields with <c>#if</c>. Content is serialized with the scripts the editor has loaded, so a content
    /// build refuses to run when the defines changed since they were compiled (a build profile switch that hasn't been
    /// recompiled yet), and a player refuses shipped content built with other defines. Unity's own defines follow from
    /// the target, version and settings, which are checked elsewhere.
    /// </summary>
    internal static partial class ScriptingDefines
    {
        private static string[] s_Compiled;

        /// <summary>The defines the loaded scripts were compiled with, sorted.</summary>
        public static string[] Compiled => s_Compiled ??= Current();

        /// <summary>The defines scripts compile with now, sorted; differs from <see cref="Compiled"/> until they recompile.</summary>
        public static string[] Current()
        {
            var defines = new SortedSet<string>(StringComparer.Ordinal);
            NamedBuildTarget target = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget));
            defines.UnionWith(PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Select(d => d.Trim()).Where(d => d.Length > 0));
            BuildProfile profile = BuildProfile.GetActiveBuildProfile();
            if (profile != null && profile.scriptingDefines != null)
            {
                defines.UnionWith(profile.scriptingDefines.Where(d => !string.IsNullOrWhiteSpace(d)).Select(d => d.Trim()));
            }

            return defines.ToArray();
        }

        /// <summary>True when the loaded scripts were compiled with the defines in effect now.</summary>
        public static bool AreCompiled => Compiled.SequenceEqual(Current());

        /// <summary>Describes how <paramref name="built"/> differs from <paramref name="expected"/>; null when they're the same.</summary>
        public static string Difference(IReadOnlyCollection<string> built, IReadOnlyCollection<string> expected)
        {
            List<string> missing = expected.Except(built).ToList();
            List<string> extra = built.Except(expected).ToList();
            if (missing.Count == 0 && extra.Count == 0)
            {
                return null;
            }

            var parts = new List<string>();
            if (missing.Count > 0)
            {
                parts.Add($"without {string.Join(", ", missing)}");
            }

            if (extra.Count > 0)
            {
                parts.Add($"with {string.Join(", ", extra)}");
            }

            return string.Join(" and ", parts);
        }

        [OnCodeLoaded]
        private static void RecordCompiled()
        {
            s_Compiled = Current();
        }
    }
}
