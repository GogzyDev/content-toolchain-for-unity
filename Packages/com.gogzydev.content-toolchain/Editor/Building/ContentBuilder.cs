using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace ContentToolchain
{
    /// <summary>
    /// Builds content profiles into content directories: checks them, finds their roots, predicts assets that would ship
    /// twice, builds each into its output folder, and reports what happened. The editor UI, the command line and project
    /// code all build through it.
    /// </summary>
    /// <remarks>
    /// A content directory is built into a temporary folder next to its output folder and moved into place only when the
    /// build succeeds, so a failed build leaves the previous one intact. An output folder is replaced only when it's empty
    /// or holds a previous content build, so a wrong output path can't delete unrelated files.
    /// </remarks>
    public static class ContentBuilder
    {
        private const string k_BuildingSuffix = ".building";
        private const string k_UnityManifestFile = "BuildManifestHash.txt";
        private const int k_MaxListed = 10;

        /// <summary>The last build's result, kept across editor sessions; null before the first build.</summary>
        public static ContentBuildResult LastResult => ContentBuildResult.Last();

        /// <summary>Builds every content profile in the project.</summary>
        public static ContentBuildResult BuildAll(ContentBuildOptions options = null)
        {
            return Build(ContentProfiles.FindAll(), options);
        }

        /// <summary>Builds one profile.</summary>
        public static ContentBuildResult Build(ContentProfile profile, ContentBuildOptions options = null)
        {
            return Build(new[] { profile }, options);
        }

        /// <summary>
        /// Builds <paramref name="profiles"/> for the active build target, with the scripts compiled for the active build
        /// profile, so the content matches the players built from it. To build for another target or profile, activate it
        /// first and wait for the scripts to compile, or use the build profile's Build Content button, which does both.
        /// Nothing is built when a check finds an error, or a <see cref="ContentBuildEvents.BuildStarting"/> or
        /// <see cref="ContentBuildEvents.ProfileBuilding"/> handler stops the build. Problems are logged and in the result.
        /// </summary>
        public static ContentBuildResult Build(IReadOnlyList<ContentProfile> profiles, ContentBuildOptions options = null)
        {
            options ??= new ContentBuildOptions();
            profiles = (profiles ?? Array.Empty<ContentProfile>()).Where(p => p != null).Distinct().ToList();
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            var result = new ContentBuildResult(target);
            Stopwatch clock = Stopwatch.StartNew();

            string refusal = Refusal(profiles);
            if (refusal != null)
            {
                result.Problem(CheckSeverity.Error, refusal);
                return Finish(result, "Nothing was built.", clock);
            }

            Run(profiles, options, target, result);

            int built = result.Profiles.Count(p => p.Succeeded);
            string message = result.Profiles.Count == 0
                ? "Nothing was built."
                : $"Built {built} of {result.Profiles.Count} content profile(s) for {target}.";
            return Finish(result, message, clock);
        }

        /// <summary>A failed build that never started, logged and reported like any other; for callers that refuse early.</summary>
        internal static ContentBuildResult Refuse(string message)
        {
            var result = new ContentBuildResult(EditorUserBuildSettings.activeBuildTarget);
            result.Problem(CheckSeverity.Error, message);
            return Finish(result, "Nothing was built.", Stopwatch.StartNew());
        }

        private static string Refusal(IReadOnlyList<ContentProfile> profiles)
        {
            if (profiles.Count == 0)
            {
                return "There are no content profiles to build. Create one with Assets > Create > Content Toolchain > Content Profile.";
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return "Content can't be built in Play mode. Exit Play mode and build again.";
            }

            if (EditorApplication.isCompiling || BuildPipeline.isBuildingPlayer)
            {
                return "Content can't be built while scripts compile or another build runs. Wait for it to finish and build again.";
            }

            if (!ScriptingDefines.AreCompiled)
            {
                string difference = ScriptingDefines.Difference(ScriptingDefines.Compiled, ScriptingDefines.Current());
                return $"Content can't be built yet: the scripting defines changed since the scripts were compiled (they were compiled {difference}), and content is serialized with the compiled scripts. Wait for the scripts to compile, then build again.";
            }

            return null;
        }

        private static void Run(IReadOnlyList<ContentProfile> profiles, ContentBuildOptions options, BuildTarget target, ContentBuildResult result)
        {
            AssetDatabase.SaveAssets();

            var starting = new BuildStartingEventArgs(profiles, target);
            ContentBuildEvents.RaiseBuildStarting(starting);
            if (starting.FailureMessage != null)
            {
                result.Problem(CheckSeverity.Error, starting.FailureMessage);
                return;
            }

            CheckReport report = ContentChecks.Run(profiles);
            foreach (CheckIssue issue in report.Issues)
            {
                result.Problem(issue.Severity, issue.Message, issue.Profile);
            }

            if (report.HasErrors)
            {
                return;
            }

            try
            {
                Dictionary<ContentProfile, List<string>> indexes = SaveIndexes(report.Discoveries, result);
                if (indexes == null)
                {
                    return;
                }

                var roots = new Dictionary<ContentProfile, List<string>>();
                var metadata = new Dictionary<ContentProfile, Dictionary<string, string>>();
                foreach (DiscoveryResult discovery in report.Discoveries)
                {
                    List<string> profileRoots = CollectRoots(discovery, indexes[discovery.Profile], target, result, out Dictionary<string, string> profileMetadata);
                    if (profileRoots == null)
                    {
                        return;
                    }

                    roots[discovery.Profile] = profileRoots;
                    metadata[discovery.Profile] = profileMetadata;
                }

                BuildAll(profiles, roots, metadata, options, target, result);
            }
            finally
            {
                GeneratedAssets.Delete();
            }
        }

        // Generates every Indexed type's index and saves them all in one asset batch; null when one can't be generated.
        private static Dictionary<ContentProfile, List<string>> SaveIndexes(IReadOnlyList<DiscoveryResult> discoveries, ContentBuildResult result)
        {
            var generated = new List<(ContentProfile Profile, string BuildName, ContentIndex Index)>();
            foreach (DiscoveryResult discovery in discoveries)
            {
                ContentProfile profile = discovery.Profile;
                foreach (IGrouping<Type, DiscoveredAsset> group in discovery.Assets.Where(a => a.ContentType.Mode == ContentTypeMode.Indexed).GroupBy(a => a.ContentType.Type))
                {
                    ContentType entry = profile.ContentTypes.First(t => t.Type == group.Key);
                    ContentIndexGenerator.Result index = ContentIndexGenerator.Generate(entry, group.Select(a => a.Path).ToList());
                    if (index.Index == null || index.HasErrors)
                    {
                        result.Problem(CheckSeverity.Error, $"the content index of {group.Key.Name} couldn't be generated: {string.Join(" ", index.Plan.Problems.Select(p => p.Message))}", profile);
                        return null;
                    }

                    index.Index.name = $"{profile.BuildName} {index.Index.name}";
                    generated.Add((profile, profile.BuildName, index.Index));
                }
            }

            GeneratedAssets.Delete();
            List<string> paths = GeneratedAssets.Save(generated.Select(g => (UnityEngine.Object)g.Index).ToList());
            var byProfile = discoveries.ToDictionary(d => d.Profile, d => new List<string>());
            for (int i = 0; i < generated.Count; i++)
            {
                byProfile[generated[i].Profile].Add(paths[i]);
            }

            return byProfile;
        }

        private static void BuildAll(IReadOnlyList<ContentProfile> profiles, Dictionary<ContentProfile, List<string>> roots, Dictionary<ContentProfile, Dictionary<string, string>> metadata, ContentBuildOptions options, BuildTarget target, ContentBuildResult result)
        {
            HashSet<string> shippedWith = ShippedWith(profiles, options);
            if (options.PredictDuplicates)
            {
                PredictDuplicates(profiles, roots, target, shippedWith, result);
            }

            // Unity's build unloads assets, profiles included, so building works from copies of their settings.
            List<Snapshot> snapshots = profiles.Select(p => new Snapshot(p, roots[p], metadata[p], target)).ToList();
            var built = new List<ProfileBuildResult>();
            foreach (Snapshot snapshot in snapshots)
            {
                ProfileBuildResult profileResult = BuildOne(snapshot, target, options, result);
                if (profileResult.Succeeded)
                {
                    built.Add(profileResult);
                }
            }

            result.SetDuplicates(FindDuplicates(built.Select(b => (b.ProfileGuid, b.BuildName, (IReadOnlyDictionary<string, string>)b.Assets.ToDictionary(a => a, a => (string)null))).ToList(), target, shippedWith));
            Report(result, result.Duplicates, "ship", exact: true);
        }

        private static List<string> CollectRoots(DiscoveryResult discovery, List<string> indexes, BuildTarget target, ContentBuildResult result, out Dictionary<string, string> metadata)
        {
            ContentProfile profile = discovery.Profile;
            List<string> roots = discovery.Assets.Where(a => a.ContentType.Mode == ContentTypeMode.Root).Select(a => a.Path).Concat(indexes).ToList();
            var args = new ProfileBuildingEventArgs(profile, target, roots);
            ContentBuildEvents.RaiseProfileBuilding(args);
            metadata = args.Metadata;
            if (args.FailureMessage != null)
            {
                result.Problem(CheckSeverity.Error, $"wasn't built: {args.FailureMessage}", profile);
                return null;
            }

            string badKey = metadata.Keys.FirstOrDefault(string.IsNullOrEmpty);
            if (badKey != null || metadata.Values.Any(v => v == null))
            {
                result.Problem(CheckSeverity.Error, "a ProfileBuilding handler added metadata with an empty key or a null value. Give every entry a key and a value (an empty string is fine).", profile);
                return null;
            }

            var problems = new List<string>();
            foreach (string path in roots.Distinct())
            {
                Type type = string.IsNullOrEmpty(path) ? null : AssetDatabase.GetMainAssetTypeAtPath(path);
                if (type == null)
                {
                    problems.Add($"'{path}' isn't an asset");
                }
                else if (!typeof(ScriptableObject).IsAssignableFrom(type))
                {
                    problems.Add($"'{path}' is a {type.Name}, not a ScriptableObject");
                }
            }

            if (problems.Count > 0)
            {
                result.Problem(CheckSeverity.Error, $"a ProfileBuilding handler left roots that can't be built ({string.Join("; ", problems)}). Only main assets of ScriptableObject types can be roots.", profile);
                return null;
            }

            return roots.Distinct().ToList();
        }

        private static void PredictDuplicates(IReadOnlyList<ContentProfile> profiles, Dictionary<ContentProfile, List<string>> roots, BuildTarget target, HashSet<string> shippedWith, ContentBuildResult result)
        {
            TypeDB playerTypes = DependencyPrediction.IsExact ? DependencyPrediction.CompilePlayerTypes(target) : null;
            var notes = new HashSet<string>();
            var predicted = new List<(string, string, IReadOnlyDictionary<string, string>)>();
            foreach (ContentProfile profile in profiles)
            {
                Dictionary<string, string> assets = DependencyPrediction.Predict(roots[profile], target, playerTypes, notes);
                predicted.Add((GuidOf(profile), profile.BuildName, assets));
            }

            bool exact = DependencyPrediction.IsExact;
            if (!exact && DependencyPrediction.FallbackReason != null)
            {
                result.Problem(CheckSeverity.Warning, DependencyPrediction.FallbackReason);
            }

            foreach (string note in notes)
            {
                result.Problem(CheckSeverity.Warning, note);
            }

            result.SetPredicted(FindDuplicates(predicted, target, shippedWith), exact);
            Report(result, result.PredictedDuplicates, exact ? "would ship" : "may ship", exact);
        }

        // The GUIDs of the profiles whose last builds ship with these: the given ones, those linked to the same players,
        // or null (every profile built for the target) when nothing links them.
        private static HashSet<string> ShippedWith(IReadOnlyList<ContentProfile> profiles, ContentBuildOptions options)
        {
            IEnumerable<ContentProfile> others = options.ShippedWith;
            if (others == null)
            {
                var linked = new HashSet<ContentProfile>(profiles);
                List<ContentPlayerLink> links = ContentPlayerLink.FindAll().Select(p => p.Link).Where(l => l != null && l.Profiles.Any(e => linked.Contains(e.Profile))).ToList();
                if (links.Count == 0)
                {
                    return null;
                }

                others = links.SelectMany(l => l.Profiles.Select(e => e.Profile));
            }

            return new HashSet<string>(others.Where(p => p != null).Select(GuidOf));
        }

        // Compares the given directories with each other and with the last builds of the profiles they ship with.
        private static List<ContentDuplicate> FindDuplicates(IReadOnlyList<(string ProfileGuid, string BuildName, IReadOnlyDictionary<string, string> Assets)> directories, BuildTarget target, HashSet<string> shippedWith)
        {
            var all = directories.ToList();
            // A previous build with a build name being built now is the same directory: they replace each other, never ship together.
            var included = new HashSet<string>(directories.Select(d => d.ProfileGuid));
            var names = new HashSet<string>(directories.Select(d => d.BuildName), StringComparer.OrdinalIgnoreCase);
            foreach (ContentBuildHistory.Entry entry in ContentBuildHistory.LoadAll(target).Where(e => !included.Contains(e.ProfileGuid) && !names.Contains(e.BuildName) && (shippedWith == null || shippedWith.Contains(e.ProfileGuid))))
            {
                all.Add((entry.ProfileGuid, entry.BuildName, entry.Assets.ToDictionary(a => a, a => (string)null)));
            }

            var duplicates = new Dictionary<string, ContentDuplicate>(StringComparer.Ordinal);
            var owners = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < all.Count; i++)
            {
                foreach (KeyValuePair<string, string> asset in all[i].Assets)
                {
                    if (!owners.TryGetValue(asset.Key, out int first))
                    {
                        owners[asset.Key] = i;
                        continue;
                    }

                    if (!duplicates.TryGetValue(asset.Key, out ContentDuplicate duplicate))
                    {
                        duplicate = new ContentDuplicate(asset.Key);
                        duplicate.Add(all[first].BuildName, all[first].Assets[asset.Key]);
                        duplicates[asset.Key] = duplicate;
                    }

                    duplicate.Add(all[i].BuildName, asset.Value);
                }
            }

            // Only report what involves a directory of this build; duplicates between earlier builds were reported then.
            var current = new HashSet<string>(directories.Select(d => d.BuildName));
            return duplicates.Values.Where(d => d.BuildNames.Any(current.Contains)).OrderBy(d => d.AssetPath, StringComparer.Ordinal).ToList();
        }

        private static void Report(ContentBuildResult result, IReadOnlyList<ContentDuplicate> duplicates, string verb, bool exact)
        {
            List<ContentDuplicate> project = duplicates.Where(d => !d.IsPackageAsset).ToList();
            int package = duplicates.Count - project.Count;
            if (project.Count > 0)
            {
                string listed = string.Join("\n  ", project.Take(k_MaxListed));
                string more = project.Count > k_MaxListed ? $"\n  …and {project.Count - k_MaxListed} more (see the Build Report)" : string.Empty;
                string approximate = exact ? string.Empty : " (approximate)";
                result.Problem(CheckSeverity.Warning, $"{project.Count} asset(s) {verb} in more than one content directory, as separate copies{approximate}. Move them into one directory, or reference them with Loadable from the others:\n  {listed}{more}");
            }

            if (package > 0)
            {
                result.Problem(CheckSeverity.Warning, $"{package} package asset(s) {verb} in more than one content directory, such as render pipeline shaders every directory needs. Content directories can't share them; the Build Report lists them.");
            }
        }

        private static ProfileBuildResult BuildOne(Snapshot profile, BuildTarget target, ContentBuildOptions options, ContentBuildResult result)
        {
            string output = profile.Output;
            List<string> roots = profile.Roots;
            var built = new ProfileBuildResult(profile.Name, profile.Guid, profile.BuildName, output);
            built.EditableRoots.AddRange(roots);
            result.EditableProfiles.Add(built);
            Stopwatch clock = Stopwatch.StartNew();

            string failure = output == null ? "its output path is empty. Set one in the profile." : CheckOutputFolder(output);
            if (failure == null && roots.Count == 0)
            {
                failure = "it has no roots, so there's nothing to build.";
            }

            if (failure != null)
            {
                return Fail(built, result, profile, failure, clock);
            }

            string building = output + k_BuildingSuffix;
            try
            {
                DeleteFolder(building);
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                var parameters = new BuildContentDirectoryParameters
                {
                    name = profile.BuildName,
                    outputPath = building,
                    rootAssetPaths = roots.ToArray(),
                    options = BuildOptions(profile, options),
                    compression = profile.Compression.ToBuildCompression(),
                };

                BuildReport report = BuildPipeline.BuildContentDirectory(parameters);
                if (report.summary.result != BuildResult.Succeeded)
                {
                    DeleteFolder(building);
                    return Fail(built, result, profile, $"Unity's build {report.summary.result} with {report.summary.totalErrors} error(s); the console has them. The previous build in the output folder was kept.", clock);
                }

                WriteBuildInfo(profile, target, building);
                DeleteFolder(output);
                Directory.Move(building, output);

                List<string> sources = report.contentSummary.assetStats.Select(s => s.sourceAssetPath).Where(DependencyPrediction.IsContent).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();
                List<string> assets = sources.Where(p => !GeneratedAssets.Contains(p)).ToList();
                var unreadable = new List<string>();
                List<string> managedTypes = ManagedReferenceTypes.In(sources, unreadable);
                if (unreadable.Count > 0)
                {
                    result.Problem(CheckSeverity.Warning, $"{unreadable.Count} asset(s) are saved in binary, so their [SerializeReference] types can't be read and players don't preserve them from code stripping: {string.Join(", ", unreadable.Take(k_MaxListed))}. Save them as text (Project Settings > Editor > Asset Serialization > Force Text), or preserve the types with [Preserve] or link.xml.", profile.Name, profile.Guid);
                }

                List<string> files = Directory.GetFiles(output, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(output, f).Replace('\\', '/')).OrderBy(f => f, StringComparer.Ordinal).ToList();
                long size = files.Sum(f => new FileInfo(Path.Combine(output, f)).Length);
                built.Finish(true, $"Built {roots.Count} root(s), {EditorUtility.FormatBytes(size)}, into {ContentOutputPath.ForDisplay(output)}.", assets, files, size, clock.Elapsed);

                // A profile that isn't saved as an asset has no GUID to keep its history under.
                if (!string.IsNullOrEmpty(profile.Guid))
                {
                    ContentBuildHistory.Save(new ContentBuildHistory.Entry
                    {
                        ProfileGuid = profile.Guid,
                        BuildName = profile.BuildName,
                        BuildTarget = target.ToString(),
                        OutputFolder = output,
                        Assets = assets,
                        ManagedReferenceTypes = managedTypes,
                    });
                }

                return built;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                DeleteFolder(building);
                return Fail(built, result, profile, $"writing the output failed: {exception.Message}. Close programs using files in {ContentOutputPath.ForDisplay(output)} and build again.", clock);
            }
        }

        /// <summary>Null when the folder may be replaced: missing, empty, or a previous content build.</summary>
        internal static string CheckOutputFolder(string output)
        {
            if (ContentOutputPath.IsImportedByUnity(output))
            {
                return $"its output folder {ContentOutputPath.ForDisplay(output)} is inside Assets or Packages, where Unity would import the built files. Pick a folder outside them, such as Builds/.";
            }

            if (File.Exists(output))
            {
                return $"its output path {ContentOutputPath.ForDisplay(output)} is a file. Pick a folder.";
            }

            if (!Directory.Exists(output) || !Directory.EnumerateFileSystemEntries(output).Any() || IsContentBuild(output))
            {
                return null;
            }

            return $"its output folder {ContentOutputPath.ForDisplay(output)} has files but no previous content build, so it wasn't replaced. Pick another output path, or empty the folder yourself.";
        }

        /// <summary>True when the folder holds a content build: ours, or Unity's from before the package wrote build info.</summary>
        internal static bool IsContentBuild(string folder)
        {
            return File.Exists(Path.Combine(folder, ContentBuildInfo.FILE_NAME)) || File.Exists(Path.Combine(folder, k_UnityManifestFile));
        }

        private static BuildContentOptions BuildOptions(Snapshot profile, ContentBuildOptions options)
        {
            BuildContentOptions flags = BuildContentOptions.None;
            if (profile.UseArchive || profile.Compression != ContentCompression.Uncompressed)
            {
                flags |= BuildContentOptions.UseArchive;
            }

            if (!profile.WriteTypeTrees)
            {
                flags |= BuildContentOptions.DisableWriteTypeTree | BuildContentOptions.SerializeUnityVersion;
            }

            if (options.CleanBuildCache)
            {
                flags |= BuildContentOptions.CleanBuildCache;
            }

            return flags;
        }

        private static void WriteBuildInfo(Snapshot profile, BuildTarget target, string folder)
        {
            string packageVersion = PackageInfo.FindForAssembly(typeof(ContentBuilder).Assembly)?.version ?? "unknown";
            var info = new ContentBuildInfo(profile.BuildName, target.ToString(), Application.unityVersion, packageVersion, profile.WriteTypeTrees, profile.Compression.ToString(), profile.Guid, DateTime.UtcNow, ContentLayoutHash.Compute(), ScriptingDefines.Compiled, profile.Metadata);
            File.WriteAllText(Path.Combine(folder, ContentBuildInfo.FILE_NAME), info.ToJson());
        }

        private static ProfileBuildResult Fail(ProfileBuildResult built, ContentBuildResult result, Snapshot profile, string reason, Stopwatch clock)
        {
            built.Finish(false, $"Not built: {reason}", null, null, 0, clock.Elapsed);
            result.Problem(CheckSeverity.Error, $"wasn't built: {reason}", profile.Name, profile.Guid);
            return built;
        }

        private static ContentBuildResult Finish(ContentBuildResult result, string message, Stopwatch clock)
        {
            result.Finish(message, clock.Elapsed);
            Log(result);
            result.Save();
            ContentBuildEvents.RaiseBuildFinished(result);
            return result;
        }

        private static void Log(ContentBuildResult result)
        {
            foreach (ContentBuildProblem problem in result.Problems)
            {
                Object context = problem.Profile;
                if (problem.Severity == CheckSeverity.Error)
                {
                    Debug.LogError(problem.ToString(), context);
                }
                else
                {
                    Debug.LogWarning(problem.ToString(), context);
                }
            }

            string summary = $"Content Toolchain: {result.Message} {result.Errors} error(s), {result.Warnings} warning(s), {result.Duration.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)} s.";
            if (result.Succeeded)
            {
                Debug.Log(summary);
            }
            else
            {
                Debug.LogError(summary);
            }
        }

        private static void DeleteFolder(string folder)
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }

        private static string GuidOf(ContentProfile profile)
        {
            return AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(profile));
        }

        /// <summary>The settings of one profile that building needs, read before Unity's build unloads the profile.</summary>
        private sealed class Snapshot
        {
            public Snapshot(ContentProfile profile, List<string> roots, Dictionary<string, string> metadata, BuildTarget target)
            {
                Metadata = metadata;
                Name = profile.name;
                Guid = GuidOf(profile);
                BuildName = profile.BuildName;
                Output = ContentOutputPath.Resolve(profile, target);
                Compression = profile.Compression;
                UseArchive = profile.UseArchive;
                WriteTypeTrees = profile.WriteTypeTrees;
                Roots = roots;
            }

            public string Name { get; }

            public string Guid { get; }

            public string BuildName { get; }

            public string Output { get; }

            public ContentCompression Compression { get; }

            public bool UseArchive { get; }

            public bool WriteTypeTrees { get; }

            public List<string> Roots { get; }

            public Dictionary<string, string> Metadata { get; }
        }
    }
}
