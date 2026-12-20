using System;
using System.Collections.Generic;
using System.IO;

namespace ContentToolchain
{
    /// <summary>Setup mistakes in one profile: its build name, content types, rules, and finding nothing.</summary>
    internal sealed class ProfileSetupCheck : ContentCheck
    {
        public override void CheckProfile(ProfileCheckContext context)
        {
            ContentProfile profile = context.Profile;
            if (profile.BuildName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || profile.BuildName.IndexOfAny(new[] { '/', '\\', ':' }) >= 0)
            {
                context.Error($"the build name '{profile.BuildName}' can't be used as a folder name. Remove characters like / \\ : * ? \" < > |.");
            }

            CheckContentTypes(context, profile);

            if (profile.IncludeRules.Count == 0)
            {
                context.Error("no Include rules, so it finds nothing. Add a rule, such as Everywhere or Folders.");
            }

            foreach (DiscoveryProblem problem in context.Discovery.Problems)
            {
                if (problem.Severity == CheckSeverity.Error)
                {
                    context.Error(problem.Message);
                }
                else
                {
                    context.Warning(problem.Message);
                }
            }

            if (context.Discovery.Assets.Count == 0 && profile.ContentTypes.Count > 0 && profile.IncludeRules.Count > 0)
            {
                context.Warning("its rules find no assets, so its content directory would be empty.");
            }
        }

        private static void CheckContentTypes(ProfileCheckContext context, ContentProfile profile)
        {
            if (profile.ContentTypes.Count == 0)
            {
                context.Error("no content types. Add the ScriptableObject types this content directory ships.");
                return;
            }

            var seen = new HashSet<Type>();
            foreach (ContentType entry in profile.ContentTypes)
            {
                if (entry.Script == null)
                {
                    context.Warning("a content type entry is empty.");
                }
                else if (!ContentTypes.IsValid(entry.Type, out string reason))
                {
                    context.Error($"content type '{entry.Script.name}': {reason}", entry.Script);
                }
                else if (!seen.Add(entry.Type))
                {
                    context.Error($"the content type {entry.Type.Name} is listed twice; keep one entry.", entry.Script);
                }
            }
        }
    }
}
