using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Runs a profile's discovery rules: what the Include rules find, minus what the Exclude rules find, each asset
    /// matched to the most specific of the profile's content types. Rules that throw become errors, so one broken rule
    /// can't hide the others.
    /// </summary>
    internal static class ContentDiscovery
    {
        private sealed class Found
        {
            public readonly List<string> Reasons = new List<string>();
        }

        public static DiscoveryResult Run(ContentProfile profile)
        {
            var problems = new List<DiscoveryProblem>();
            List<(ContentType Entry, Type Type)> contentTypes = ValidContentTypes(profile);
            IReadOnlyList<Type> profileTypes = contentTypes.Select(t => t.Type).ToList();

            Dictionary<string, Found> included = RunRules(profile, profile.IncludeRules, false, profileTypes, problems);
            Dictionary<string, Found> excluded = RunRules(profile, profile.ExcludeRules, true, profileTypes, problems);

            var assets = new List<DiscoveredAsset>();
            var excludedAssets = new List<DiscoveredAsset>();
            foreach (KeyValuePair<string, Found> pair in included.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                Type mainType = AssetDatabase.GetMainAssetTypeAtPath(pair.Key);
                ContentType entry = MostSpecific(contentTypes, mainType);
                if (excluded.TryGetValue(pair.Key, out Found exclusion))
                {
                    excludedAssets.Add(new DiscoveredAsset(pair.Key, mainType, entry, pair.Value.Reasons, exclusion.Reasons));
                }
                else
                {
                    assets.Add(new DiscoveredAsset(pair.Key, mainType, entry, pair.Value.Reasons, Array.Empty<string>()));
                }
            }

            return new DiscoveryResult(profile, assets, excludedAssets, problems);
        }

        /// <summary>The profile's entries whose type can be content; the checks report the others.</summary>
        public static List<(ContentType Entry, Type Type)> ValidContentTypes(ContentProfile profile)
        {
            var result = new List<(ContentType, Type)>();
            foreach (ContentType entry in profile.ContentTypes)
            {
                Type type = entry.Type;
                if (ContentTypes.IsValid(type, out _) && result.All(r => r.Item2 != type))
                {
                    result.Add((entry, type));
                }
            }

            return result;
        }

        private static Dictionary<string, Found> RunRules(ContentProfile profile, IReadOnlyList<DiscoveryRule> rules,
            bool isExclude, IReadOnlyList<Type> profileTypes, List<DiscoveryProblem> problems)
        {
            var found = new Dictionary<string, Found>(StringComparer.Ordinal);
            string list = isExclude ? "Exclude" : "Include";
            foreach (DiscoveryRule rule in rules)
            {
                if (rule == null)
                {
                    problems.Add(new DiscoveryProblem(null, CheckSeverity.Warning,
                        $"An {list} rule's class is missing (deleted or renamed); the rule is skipped. Restore the class, or rename it with [MovedFrom], or remove the rule."));
                    continue;
                }

                string name = rule.DisplayName;
                IReadOnlyList<Type> types = RuleTypes(rule, profileTypes, out List<string> typeProblems);
                foreach (string message in typeProblems)
                {
                    problems.Add(new DiscoveryProblem(rule, CheckSeverity.Error, $"{name}: {message}"));
                }

                DiscoveryContext context = null;
                context = new DiscoveryContext(profile, rule, isExclude, types, Add, Report);
                try
                {
                    rule.Discover(context);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                    problems.Add(new DiscoveryProblem(rule, CheckSeverity.Error, $"{name}: the rule failed with {exception.GetType().Name}: {exception.Message}"));
                }

                void Add(string path, string reason)
                {
                    if (!context.Accepts(path))
                    {
                        problems.Add(new DiscoveryProblem(rule, CheckSeverity.Warning, $"{name}: '{path}' {WhyNotAccepted(path, types)}, so it's ignored."));
                        return;
                    }

                    if (!found.TryGetValue(path, out Found entry))
                    {
                        entry = new Found();
                        found.Add(path, entry);
                    }

                    entry.Reasons.Add(string.IsNullOrWhiteSpace(reason) ? name : $"{name}: {reason}");
                }

                void Report(CheckSeverity severity, string message)
                {
                    problems.Add(new DiscoveryProblem(rule, severity, $"{name}: {message}"));
                }
            }

            return found;
        }

        /// <summary>The profile's types narrowed by the rule's "only these types": each must be one of them or derive from one.</summary>
        private static IReadOnlyList<Type> RuleTypes(DiscoveryRule rule, IReadOnlyList<Type> profileTypes, out List<string> problems)
        {
            problems = new List<string>();
            if (rule.OnlyTypes.Count == 0)
            {
                return profileTypes;
            }

            var types = new List<Type>();
            foreach (MonoScript script in rule.OnlyTypes)
            {
                if (script == null)
                {
                    continue;
                }

                Type type = script.GetClass();
                if (type == null || !AssetSearch.IsOfAny(type, profileTypes))
                {
                    problems.Add($"'{script.name}' in Only Types isn't one of the profile's content types or derived from one.");
                }
                else if (!types.Contains(type))
                {
                    types.Add(type);
                }
            }

            return types;
        }

        private static string WhyNotAccepted(string path, IReadOnlyList<Type> types)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)))
            {
                return "isn't an asset in the project";
            }

            Type mainType = AssetDatabase.GetMainAssetTypeAtPath(path);
            return mainType == null
                ? "has no main asset Unity can load"
                : $"is a {mainType.Name}, not one of the rule's types ({string.Join(", ", types.Select(t => t.Name))})";
        }

        private static ContentType MostSpecific(List<(ContentType Entry, Type Type)> contentTypes, Type mainType)
        {
            ContentType best = default;
            Type bestType = null;
            foreach ((ContentType entry, Type type) in contentTypes)
            {
                if (mainType != null && type.IsAssignableFrom(mainType) && (bestType == null || bestType.IsAssignableFrom(type)))
                {
                    best = entry;
                    bestType = type;
                }
            }

            return best;
        }
    }
}
