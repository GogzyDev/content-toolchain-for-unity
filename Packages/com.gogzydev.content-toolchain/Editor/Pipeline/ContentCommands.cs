using System.Collections.Generic;
using System.Linq;
using Unity.Pipeline.Commands;

namespace ContentToolchain
{
    /// <summary>
    /// The Unity CLI's <c>unity command content …</c> commands, so scripts and agents can list profiles, see what they
    /// build, check and build content, and see what's loaded in Play mode, in an open editor. This assembly compiles only
    /// when the project has com.unity.pipeline, which stays optional. The commands are thin: what they report comes from
    /// <see cref="ContentCommandRecords"/>, which the tests cover, and their exit codes match the batchmode entry points.
    /// </summary>
    internal static class ContentCommands
    {
        private const string k_Group = "content";
        private const string k_Profiles = "Profiles by asset name or build name, separated by commas; every profile if left out.";

        [CliGroupCommand(k_Group, "List the content profiles: name, build name, asset path, output folder and content types.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Profiles(CommandContext cmd)
        {
            foreach (ContentProfile profile in ContentProfiles.FindAll())
            {
                cmd.Result.WriteRecord(ContentCommandRecords.Profile(profile));
            }

            return ExitCode.Success;
        }

        [CliGroupCommand(k_Group, "Show what a profile would build, with why each asset is in; with --excluded, what its exclude rules leave out.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Roots(
            CommandContext cmd,
            [CliArg("profile", "The profile, by asset name or build name.", Required = true)] string profile,
            [CliArg("excluded", "List the assets the exclude rules leave out, and the rules that do.")] bool excluded = false)
        {
            if (!Resolve(cmd, profile, out List<ContentProfile> profiles, out ExitCode failure))
            {
                return failure;
            }

            DiscoveryResult discovery = profiles[0].Discover();
            foreach (ContentCommandRecords.AssetRecord asset in ContentCommandRecords.Assets(discovery, excluded))
            {
                cmd.Result.WriteRecord(asset);
            }

            foreach (DiscoveryProblem problem in discovery.Problems)
            {
                if (problem.Severity == CheckSeverity.Error)
                {
                    cmd.Log.Error(problem.Message);
                }
                else
                {
                    cmd.Log.Warning(problem.Message);
                }
            }

            return ExitCode.Success;
        }

        [CliGroupCommand(k_Group, "Check content profiles without building; one record per issue. Fails on errors, and with --warnings-as-errors on warnings.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Check(
            CommandContext cmd,
            [CliArg("profiles", k_Profiles)] string profiles = null,
            [CliArg("warnings-as-errors", "Fail on warnings too.")] bool warningsAsErrors = false)
        {
            if (!Resolve(cmd, profiles, out List<ContentProfile> resolved, out ExitCode failure))
            {
                return failure;
            }

            List<ContentCommandRecords.IssueRecord> issues = ContentCommandRecords.Issues(ContentChecks.Run(resolved));
            foreach (ContentCommandRecords.IssueRecord issue in issues)
            {
                cmd.Result.WriteRecord(issue);
            }

            int errors = issues.Count(i => i.severity == nameof(CheckSeverity.Error));
            int warnings = issues.Count - errors;
            string summary = $"Checked {resolved.Count} content profile(s): {errors} error(s), {warnings} warning(s).";
            if (errors > 0 || warningsAsErrors && warnings > 0)
            {
                cmd.Log.Error(summary);
                return ExitCode.Failed;
            }

            cmd.Log.Info(summary);
            return ExitCode.Success;
        }

        [CliGroupCommand(k_Group, "Build content profiles for the active build profile and write the result. Fails when the build fails, and with --warnings-as-errors on warnings.", Effect = CommandEffect.Destructive)]
        internal static ExitCode Build(
            CommandContext cmd,
            [CliArg("profiles", k_Profiles)] string profiles = null,
            [CliArg("clean-build-cache", "Build everything again instead of reusing Unity's content build cache.")] bool cleanBuildCache = false,
            [CliArg("warnings-as-errors", "Fail on warnings too.")] bool warningsAsErrors = false)
        {
            if (!Resolve(cmd, profiles, out List<ContentProfile> resolved, out ExitCode failure))
            {
                return failure;
            }

            ContentBuildResult result = ContentBuilder.Build(resolved, new ContentBuildOptions { CleanBuildCache = cleanBuildCache });
            cmd.Result.Write(ContentCommandRecords.Build(result));
            if (!result.Succeeded || warningsAsErrors && result.Warnings > 0)
            {
                cmd.Log.Error(result.Succeeded ? $"{result.Message} It had {result.Warnings} warning(s), which --warnings-as-errors fails on." : result.Message);
                return ExitCode.Failed;
            }

            return ExitCode.Success;
        }

        [CliGroupCommand(k_Group, "Show the last content build's result.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Status(CommandContext cmd)
        {
            ContentBuildResult result = ContentBuilder.LastResult;
            if (result == null)
            {
                cmd.Log.Error("No content has been built in this project yet; run content build.");
                return ExitCode.NotFound;
            }

            cmd.Result.Write(ContentCommandRecords.Build(result));
            return ExitCode.Success;
        }

        [CliGroupCommand(k_Group, "In Play mode, show the registered content directories, what's loaded from them and which loader holds it.", Effect = CommandEffect.ReadOnly)]
        internal static ExitCode Loaded(CommandContext cmd)
        {
            object snapshot = ContentCommandRecords.Loaded();
            if (snapshot == null)
            {
                cmd.Log.Error("The editor isn't in Play mode, so no content is loaded; enter Play mode (editor playmode start) first.");
                return ExitCode.Failed;
            }

            cmd.Result.Write(snapshot);
            return ExitCode.Success;
        }

        private static bool Resolve(CommandContext cmd, string names, out List<ContentProfile> profiles, out ExitCode failure)
        {
            ContentCommandRecords.ResolveFailure result = ContentCommandRecords.ResolveProfiles(names, out profiles, out string problem);
            failure = result == ContentCommandRecords.ResolveFailure.NotFound ? ExitCode.NotFound : ExitCode.InvalidUsage;
            if (result != ContentCommandRecords.ResolveFailure.None)
            {
                cmd.Log.Error(problem);
                return false;
            }

            return true;
        }
    }
}
