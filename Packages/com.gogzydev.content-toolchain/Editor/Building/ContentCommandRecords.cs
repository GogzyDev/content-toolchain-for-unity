using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// What the Unity CLI's <c>unity command content …</c> commands report, as plain records. The commands live in an
    /// assembly that compiles only with com.unity.pipeline and can't be called from tests, so their logic is here, where
    /// the editor tests reach it, and the commands only pass it on.
    /// </summary>
    internal static class ContentCommandRecords
    {
        /// <summary>How a list of profile names failed to resolve.</summary>
        public enum ResolveFailure
        {
            None,
            NotFound,
            InvalidUsage,
        }

        public sealed class ContentTypeRecord
        {
            public string type;
            public string mode;
            public string key;
            public string[] values;
        }

        public sealed class ProfileRecord
        {
            public string name;
            public string buildName;
            public string assetPath;
            public string outputFolder;
            public ContentTypeRecord[] contentTypes;
        }

        public sealed class AssetRecord
        {
            public string path;
            public string type;
            public string contentType;
            public string[] reasons;
            public string[] excludedBy;
        }

        public sealed class IssueRecord
        {
            public string severity;
            public string profile;
            public string context;
            public string message;
        }

        public sealed class ProfileBuildRecord
        {
            public string name;
            public string buildName;
            public bool succeeded;
            public string message;
            public string outputFolder;
            public int roots;
            public int assets;
            public long size;
        }

        public sealed class ProblemRecord
        {
            public string severity;
            public string profile;
            public string message;
        }

        public sealed class DuplicateRecord
        {
            public string assetPath;
            public string[] buildNames;
        }

        public sealed class BuildRecord
        {
            public bool succeeded;
            public string message;
            public string buildTarget;
            public string finishedAt;
            public double seconds;
            public int errors;
            public int warnings;
            public ProfileBuildRecord[] profiles;
            public ProblemRecord[] problems;
            public DuplicateRecord[] duplicates;
        }

        /// <summary>
        /// The profiles a comma-separated list names, as <c>-contentProfiles</c> does; every profile when it's null or
        /// empty. On failure, <paramref name="problem"/> says what's wrong.
        /// </summary>
        public static ResolveFailure ResolveProfiles(string names, out List<ContentProfile> profiles, out string problem)
        {
            List<ContentProfile> all = ContentProfiles.FindAll();
            problem = null;
            if (string.IsNullOrWhiteSpace(names))
            {
                profiles = all;
                return ResolveFailure.None;
            }

            profiles = new List<ContentProfile>();
            foreach (string name in names.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0))
            {
                if (!ContentProfiles.TryResolve(name, all, out ContentProfile profile, out problem))
                {
                    // An unknown name is something that doesn't exist; an ambiguous one is a usage mistake.
                    return all.Any(p => string.Equals(p.name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(p.BuildName, name, StringComparison.OrdinalIgnoreCase))
                        ? ResolveFailure.InvalidUsage
                        : ResolveFailure.NotFound;
                }

                if (!profiles.Contains(profile))
                {
                    profiles.Add(profile);
                }
            }

            return ResolveFailure.None;
        }

        public static ProfileRecord Profile(ContentProfile profile)
        {
            return new ProfileRecord
            {
                name = profile.name,
                buildName = profile.BuildName,
                assetPath = AssetDatabase.GetAssetPath(profile),
                outputFolder = ContentOutputPath.ForDisplay(ContentOutputPath.Resolve(profile, EditorUserBuildSettings.activeBuildTarget)),
                contentTypes = profile.ContentTypes.Select(ContentTypeOf).ToArray(),
            };
        }

        // The key and values the index is built with, from the profile or the type's attributes, as the inspector shows them.
        private static ContentTypeRecord ContentTypeOf(ContentType type)
        {
            var record = new ContentTypeRecord { type = type.Type?.FullName ?? "(missing script)", mode = type.Mode.ToString(), key = string.Empty, values = Array.Empty<string>() };
            if (type.Mode == ContentTypeMode.Indexed && type.Type != null)
            {
                ContentIndexGenerator.Plan plan = ContentIndexGenerator.MakePlan(type);
                record.key = plan.Key?.Path ?? string.Empty;
                record.values = plan.Values.Select(v => v.Path).ToArray();
            }

            return record;
        }

        /// <summary>What the profile would build, or with <paramref name="excluded"/>, what its exclude rules leave out.</summary>
        public static List<AssetRecord> Assets(DiscoveryResult discovery, bool excluded)
        {
            return (excluded ? discovery.Excluded : discovery.Assets).Select(a => new AssetRecord
            {
                path = a.Path,
                type = a.Type?.FullName ?? string.Empty,
                contentType = a.ContentType.Type?.Name ?? string.Empty,
                reasons = a.Reasons.ToArray(),
                excludedBy = a.ExcludedBy.ToArray(),
            }).ToList();
        }

        public static List<IssueRecord> Issues(CheckReport report)
        {
            return report.Issues.Select(i => new IssueRecord
            {
                severity = i.Severity.ToString(),
                profile = i.Profile != null ? i.Profile.name : string.Empty,
                context = i.Context != null ? AssetDatabase.GetAssetPath(i.Context) : string.Empty,
                message = i.Message,
            }).ToList();
        }

        public static BuildRecord Build(ContentBuildResult result)
        {
            return new BuildRecord
            {
                succeeded = result.Succeeded,
                message = result.Message,
                buildTarget = result.BuildTarget.ToString(),
                finishedAt = result.FinishedAt.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture),
                seconds = Math.Round(result.Duration.TotalSeconds, 2),
                errors = result.Errors,
                warnings = result.Warnings,
                profiles = result.Profiles.Select(p => new ProfileBuildRecord
                {
                    name = p.ProfileName,
                    buildName = p.BuildName,
                    succeeded = p.Succeeded,
                    message = p.Message,
                    outputFolder = p.OutputFolder != null ? ContentOutputPath.ForDisplay(p.OutputFolder) : string.Empty,
                    roots = p.Roots?.Count ?? 0,
                    assets = p.Assets?.Count ?? 0,
                    size = p.Size,
                }).ToArray(),
                problems = result.Problems.Select(p => new ProblemRecord { severity = p.Severity.ToString(), profile = p.ProfileName ?? string.Empty, message = p.Message }).ToArray(),
                duplicates = result.Duplicates.Select(d => new DuplicateRecord { assetPath = d.AssetPath, buildNames = d.BuildNames.ToArray() }).ToArray(),
            };
        }

        /// <summary>The Loaded Content window's snapshot; null outside Play mode.</summary>
        public static object Loaded()
        {
            return Application.isPlaying ? ContentSnapshot.Take() : null;
        }
    }
}
