using System.Collections.Generic;
using System.Linq;

namespace ContentToolchain
{
    /// <summary>
    /// Mistakes in Indexed content types: no key, fields that can't be indexed, and keys that are empty or used twice.
    /// Finding duplicate keys reads every indexed asset, the same way a build does.
    /// </summary>
    internal sealed class IndexCheck : ContentCheck
    {
        public override void CheckProfile(ProfileCheckContext context)
        {
            foreach (ContentType entry in context.Profile.ContentTypes.Where(t => t.Mode == ContentTypeMode.Indexed && t.Type != null).GroupBy(t => t.Type).Select(g => g.First()))
            {
                if (!ContentTypes.IsValid(entry.Type, out _))
                {
                    continue;
                }

                List<string> paths = context.Discovery.Assets.Where(a => a.ContentType.Type == entry.Type).Select(a => a.Path).ToList();
                ContentIndexGenerator.Result result = ContentIndexGenerator.Generate(entry, paths);
                foreach (ContentIndexGenerator.CheckIssueDraft problem in result.Plan.Problems)
                {
                    if (problem.Severity == CheckSeverity.Error)
                    {
                        context.Error(problem.Message, problem.Context);
                    }
                    else
                    {
                        context.Warning(problem.Message, problem.Context);
                    }
                }

                if (result.Index != null)
                {
                    UnityEngine.Object.DestroyImmediate(result.Index);
                }
            }
        }
    }
}
