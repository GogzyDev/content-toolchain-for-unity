using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// The batchmode entry points, for CI and scripts:
    /// <c>Unity -batchmode -projectPath . -buildTarget Linux64 -executeMethod ContentToolchain.ContentBuildCommandLine.Build [options]</c>,
    /// or <c>.Check</c> to check profiles without building. Each exits Unity with 0 when all is well, 1 when it fails or
    /// finds errors, and 2 when the command line is wrong, so a CI step fails with it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Content builds for the active target and build profile, with its scripts; Unity's own <c>-buildTarget</c> or
    /// <c>-activeBuildProfile</c> sets them. Players with their content build with <see cref="ContentPlayerBuildCommandLine"/>. Both take
    /// <c>-contentProfiles &lt;names&gt;</c>, a comma-separated list of profiles by asset name or build name (all profiles
    /// when it's left out), and <c>-warningsAsErrors</c>, which fails on warnings too. <see cref="Build"/> also takes
    /// <c>-cleanBuildCache</c>. Other arguments are Unity's and are ignored.
    /// </para>
    /// </remarks>
    public static class ContentBuildCommandLine
    {
        /// <summary>The exit code when everything succeeded without errors.</summary>
        public const int EXIT_SUCCEEDED = 0;

        /// <summary>The exit code when the command failed or found errors; the log lists them.</summary>
        public const int EXIT_FAILED = 1;

        /// <summary>The exit code when the command line is wrong, such as an option without its value or an unknown profile.</summary>
        public const int EXIT_USAGE = 2;

        /// <summary>
        /// Builds content with the options on Unity's command line. In batchmode it then exits Unity with the exit code; in
        /// the editor it only logs the result.
        /// </summary>
        public static void Build() => Exit(RunBuild(Environment.GetCommandLineArgs()));

        /// <summary>
        /// Checks content profiles without building, with the options on Unity's command line. In batchmode it then exits
        /// Unity with the exit code; in the editor it only logs the result.
        /// </summary>
        public static void Check() => Exit(RunCheck(Environment.GetCommandLineArgs()));

        internal static int RunBuild(IReadOnlyList<string> args)
        {
            if (!TryRead(args, out Arguments arguments))
            {
                return EXIT_USAGE;
            }

            ContentBuildResult result = ContentBuilder.Build(arguments.Profiles, new ContentBuildOptions { CleanBuildCache = arguments.CleanBuildCache });
            return result.Succeeded && !(arguments.WarningsAsErrors && result.Warnings > 0) ? EXIT_SUCCEEDED : EXIT_FAILED;
        }

        internal static int RunCheck(IReadOnlyList<string> args)
        {
            if (!TryRead(args, out Arguments arguments))
            {
                return EXIT_USAGE;
            }

            CheckReport report = ContentChecks.Run(arguments.Profiles);
            report.Log();
            int errors = report.Issues.Count(i => i.Severity == CheckSeverity.Error);
            int warnings = report.Issues.Count - errors;
            bool failed = errors > 0 || arguments.WarningsAsErrors && warnings > 0;
            string summary = $"Content Toolchain: checked {arguments.Profiles.Count} content profile(s). {errors} error(s), {warnings} warning(s).";
            if (failed)
            {
                Debug.LogError(summary);
            }
            else
            {
                Debug.Log(summary);
            }

            return failed ? EXIT_FAILED : EXIT_SUCCEEDED;
        }

        internal sealed class Arguments
        {
            public List<ContentProfile> Profiles = new List<ContentProfile>();
            public bool WarningsAsErrors;
            public bool CleanBuildCache;
        }

        internal static bool TryRead(IReadOnlyList<string> args, out Arguments arguments)
        {
            arguments = new Arguments();
            string names = null;
            for (int i = 0; i < args.Count; i++)
            {
                switch (args[i])
                {
                    case "-contentProfiles" when i + 1 < args.Count && !args[i + 1].StartsWith("-", StringComparison.Ordinal):
                        names = args[++i];
                        break;
                    case "-contentProfiles":
                        Debug.LogError("Content Toolchain: -contentProfiles needs a value: profile names separated by commas.");
                        return false;
                    case "-warningsAsErrors":
                        arguments.WarningsAsErrors = true;
                        break;
                    case "-cleanBuildCache":
                        arguments.CleanBuildCache = true;
                        break;
                }
            }

            List<ContentProfile> all = ContentProfiles.FindAll();
            if (names == null)
            {
                arguments.Profiles = all;
                return true;
            }

            foreach (string name in names.Split(',').Select(n => n.Trim()).Where(n => n.Length > 0))
            {
                List<ContentProfile> matches = all.Where(p => string.Equals(p.name, name, StringComparison.OrdinalIgnoreCase)).ToList();
                if (matches.Count == 0)
                {
                    matches = all.Where(p => string.Equals(p.BuildName, name, StringComparison.OrdinalIgnoreCase)).ToList();
                }

                if (matches.Count != 1)
                {
                    string known = all.Count == 0 ? "The project has no content profiles." : $"Profiles: {string.Join(", ", all.Select(p => p.name))}.";
                    Debug.LogError(matches.Count == 0
                        ? $"Content Toolchain: no content profile is named '{name}'. {known}"
                        : $"Content Toolchain: '{name}' names {matches.Count} content profiles; use their asset names: {string.Join(", ", matches.Select(p => AssetDatabase.GetAssetPath(p)))}.");
                    return false;
                }

                if (!arguments.Profiles.Contains(matches[0]))
                {
                    arguments.Profiles.Add(matches[0]);
                }
            }

            if (arguments.Profiles.Count == 0)
            {
                Debug.LogError("Content Toolchain: -contentProfiles names no profiles. Leave it out to use every profile.");
                return false;
            }

            return true;
        }

        private static void Exit(int exitCode)
        {
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(exitCode);
            }
        }
    }
}
