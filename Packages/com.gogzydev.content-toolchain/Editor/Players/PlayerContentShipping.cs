using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Ships the content a player's build profile includes, on every player build however it starts. Each included
    /// directory is added to the player's StreamingAssets through Unity's build context, which puts it where that
    /// platform reads it (next to the player, in the APK, on the web server) without copying anything into the project.
    /// Before that it fails the build when content linked with a Build mode wasn't built for this build, or an included
    /// directory has no build for the target, was built with other scripting defines, or clashes with a hand-copied one.
    /// </summary>
    internal sealed class PlayerContentShipping : BuildPlayerProcessor
    {
        private static readonly List<Shipped> s_Shipped = new List<Shipped>();

        public override int callbackOrder => 0;

        /// <summary>
        /// The directories the build in progress ships from linked profiles, for <see cref="RuntimeSettingsBuild"/>; set
        /// again at the start of every player build.
        /// </summary>
        internal static IReadOnlyList<Shipped> Current => s_Shipped;

        public override void PrepareForBuild(BuildPlayerContext context)
        {
            s_Shipped.Clear();
            // Unity has already activated the build profile being built (checked in 6000.6, also for scripted builds).
            BuildProfile profile = BuildProfile.GetActiveBuildProfile();
            bool prepared = ContentPlayerBuild.TakePrepared(profile);
            ContentPlayerLink link = ContentPlayerLink.Of(profile);
            if (link == null || link.Profiles.Count == 0)
            {
                return;
            }

            BuildTarget target = context.BuildPlayerOptions.target;
            string folder = ContentToolchainSettings.instance.StreamingAssetsFolder;
            var problems = new List<string>();
            List<ContentProfile> built = link.Built.ToList();
            if (built.Count > 0 && !prepared)
            {
                problems.Add($"the build profile '{profile.name}' builds content ({string.Join(", ", built.Select(p => p.name))}) before the player, and this build skipped that step. Build with the Build button, ContentPlayerBuild.BuildPlayer, or ContentPlayerBuildCommandLine.Build in batchmode; a custom build handler calls ContentPlayerBuild.BuildContentFor first.");
            }

            string[] defines = ScriptingDefines.Current();
            foreach (ContentProfile content in link.Included)
            {
                string output = ContentOutputPath.Resolve(content, target);
                ContentBuildInfo info = output != null ? ReadInfo(output) : null;
                if (info == null)
                {
                    problems.Add($"'{content.name}' is shipped, but it has no content build for {target} in '{ContentOutputPath.ForDisplay(output)}'. Build it, or link it with Build and Include.");
                    continue;
                }

                string difference = ScriptingDefines.Difference(info.ScriptingDefines.ToList(), defines);
                if (difference != null)
                {
                    problems.Add($"'{content.name}' was built with other scripting defines than this player ({difference}), so its data may not match the player's scripts. Rebuild it with this build profile active, or link it with Build and Include.");
                    continue;
                }

                if (s_Shipped.Any(s => string.Equals(s.BuildName, info.BuildName, StringComparison.OrdinalIgnoreCase)))
                {
                    problems.Add($"two shipped profiles build the content directory '{info.BuildName}', and a player can register only one. Give one of them another build name.");
                    continue;
                }

                if (Directory.Exists(Path.Combine(Application.streamingAssetsPath, folder, info.BuildName)))
                {
                    problems.Add($"'{content.name}' would ship as StreamingAssets/{folder}/{info.BuildName}, which the project already has. Remove that folder, or give the profile another build name.");
                    continue;
                }

                s_Shipped.Add(new Shipped(info.BuildName, output));
            }

            if (problems.Count > 0)
            {
                s_Shipped.Clear();
                throw new BuildFailedException("Content Toolchain: the player can't be built with its content:\n  " + string.Join("\n  ", problems));
            }

            foreach (Shipped shipped in s_Shipped)
            {
                context.AddAdditionalPathToStreamingAssets(shipped.Folder, folder + "/" + shipped.BuildName);
            }

            if (s_Shipped.Count > 0 && target == BuildTarget.WebGL)
            {
                Debug.LogWarning("Content Toolchain: WebGL players can't register shipped content directories yet (they need a download step, planned). The content is shipped, but the player won't load it.");
            }
        }

        private static ContentBuildInfo ReadInfo(string folder)
        {
            string file = Path.Combine(folder, ContentBuildInfo.FILE_NAME);
            return File.Exists(file) ? ContentBuildInfo.FromJson(File.ReadAllText(file)) : null;
        }

        /// <summary>A content directory the player ships: its build name and where it was built.</summary>
        internal readonly struct Shipped
        {
            public Shipped(string buildName, string folder)
            {
                BuildName = buildName;
                Folder = folder;
            }

            public string BuildName { get; }

            public string Folder { get; }
        }
    }
}
