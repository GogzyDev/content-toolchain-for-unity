using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace ContentToolchain
{
    /// <summary>
    /// Mistakes between profiles that ship together: two directories with one name can't both be registered, two
    /// profiles with one output folder overwrite each other, and an asset in two directories ships twice, as two
    /// separate copies.
    /// </summary>
    internal sealed class ShippedTogetherCheck : ContentCheck
    {
        private const int k_MaxListed = 10;

        public override void CheckTogether(TogetherCheckContext context)
        {
            IReadOnlyList<DiscoveryResult> results = context.Discoveries;
            for (int i = 0; i < results.Count; i++)
            {
                for (int j = i + 1; j < results.Count; j++)
                {
                    ContentProfile a = results[i].Profile;
                    ContentProfile b = results[j].Profile;
                    if (string.Equals(a.BuildName, b.BuildName, StringComparison.OrdinalIgnoreCase))
                    {
                        context.Error($"Content profiles '{a.name}' and '{b.name}' have the same build name '{a.BuildName}', so only one of their directories could be registered. Rename one.", b);
                    }

                    BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
                    string outputA = ContentOutputPath.Resolve(a, target);
                    if (outputA != null && string.Equals(outputA, ContentOutputPath.Resolve(b, target), StringComparison.OrdinalIgnoreCase))
                    {
                        context.Error($"Content profiles '{a.name}' and '{b.name}' build into the same folder, {ContentOutputPath.ForDisplay(outputA)}, so one would replace the other. Give one another output path, or use the {{Name}} token.", b);
                    }

                    var paths = new HashSet<string>(results[i].Assets.Select(asset => asset.Path), StringComparer.Ordinal);
                    List<string> shared = results[j].Assets.Select(asset => asset.Path).Where(paths.Contains).ToList();
                    if (shared.Count > 0)
                    {
                        string listed = string.Join("\n  ", shared.Take(k_MaxListed));
                        string more = shared.Count > k_MaxListed ? $"\n  …and {shared.Count - k_MaxListed} more" : string.Empty;
                        context.Error($"Content profiles '{a.name}' and '{b.name}' both take {shared.Count} asset(s), which would ship twice as separate copies. Exclude them from one profile:\n  {listed}{more}", b);
                    }
                }
            }
        }
    }
}
