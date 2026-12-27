using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Runs every check, the package's and the project's, on content profiles: before builds, and from code to check
    /// profiles the way a build would.
    /// </summary>
    public static class ContentChecks
    {
        /// <summary>Discovers and checks one profile.</summary>
        public static CheckReport Run(ContentProfile profile)
        {
            return Run(new[] { profile });
        }

        /// <summary>Discovers and checks <paramref name="profiles"/>, each alone and together, as profiles shipped together.</summary>
        public static CheckReport Run(IReadOnlyList<ContentProfile> profiles)
        {
            List<DiscoveryResult> discoveries = profiles.Where(p => p != null).Select(p => p.Discover()).ToList();
            return Run(discoveries);
        }

        /// <summary>Checks discovery results that are already made, each alone and together.</summary>
        public static CheckReport Run(IReadOnlyList<DiscoveryResult> discoveries)
        {
            var issues = new List<CheckIssue>();
            foreach (Type type in CheckTypes())
            {
                foreach (DiscoveryResult discovery in discoveries)
                {
                    var context = new ProfileCheckContext(discovery, issues);
                    Guard(type, context, check => check.CheckProfile(context), discovery.Profile);
                }

                if (discoveries.Count > 1)
                {
                    var together = new TogetherCheckContext(discoveries, issues);
                    Guard(type, together, check => check.CheckTogether(together), null);
                }
            }

            return new CheckReport(discoveries, issues);
        }

        private static void Guard(Type type, CheckContext context, Action<ContentCheck> run, ContentProfile profile)
        {
            try
            {
                run((ContentCheck)Activator.CreateInstance(type));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                context.Error($"the check {type.Name} failed with {exception.GetType().Name}: {exception.Message}", null, profile);
            }
        }

        private static List<Type> s_CheckTypes;

        /// <summary>Every check class: non-abstract, with a parameterless constructor. Package checks first, then by name.</summary>
        internal static IReadOnlyList<Type> CheckTypes()
        {
            return s_CheckTypes ??= TypeCache.GetTypesDerivedFrom<ContentCheck>()
                .Where(t => !t.IsAbstract && !t.ContainsGenericParameters && t.GetConstructor(Type.EmptyTypes) != null)
                .OrderBy(t => t.Assembly == typeof(ContentCheck).Assembly ? 0 : 1)
                .ThenBy(t => t.FullName, StringComparer.Ordinal)
                .ToList();
        }
    }

    /// <summary>The issues found by <see cref="ContentChecks"/>, and the discovery results they were found in.</summary>
    public sealed class CheckReport
    {
        internal CheckReport(IReadOnlyList<DiscoveryResult> discoveries, IReadOnlyList<CheckIssue> issues)
        {
            Discoveries = discoveries;
            Issues = issues;
        }

        /// <summary>What each checked profile would ship.</summary>
        public IReadOnlyList<DiscoveryResult> Discoveries { get; }

        /// <summary>Every issue, errors and warnings.</summary>
        public IReadOnlyList<CheckIssue> Issues { get; }

        /// <summary>True when any issue is an error, so a build must not start.</summary>
        public bool HasErrors => Issues.Any(i => i.Severity == CheckSeverity.Error);

        /// <summary>Logs every issue.</summary>
        public void Log()
        {
            foreach (CheckIssue issue in Issues)
            {
                issue.Log();
            }
        }
    }
}
