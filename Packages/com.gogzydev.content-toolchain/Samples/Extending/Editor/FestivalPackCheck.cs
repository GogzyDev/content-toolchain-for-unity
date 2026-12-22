using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace ContentToolchain.Samples.Extending
{
    /// <summary>
    /// Checks the festival profiles: each ships exactly one <see cref="FestivalPack"/>, whose id becomes the build's
    /// metadata, and no two profiles ship the same festival. Errors stop the build, so a festival can't ship without
    /// the id the game skips it by. Every check class in the project runs on every profile, so it looks only at profiles
    /// that ship festival content.
    /// </summary>
    public sealed class FestivalPackCheck : ContentCheck
    {
        /// <inheritdoc/>
        public override void CheckProfile(ProfileCheckContext context)
        {
            if (!context.Discovery.Assets.Any(asset => typeof(IFestivalContent).IsAssignableFrom(asset.Type)))
            {
                return;
            }

            List<DiscoveredAsset> packs = Packs(context.Discovery).ToList();
            if (packs.Count == 0)
            {
                context.Error("It ships festival content but no Festival Pack. Add the festival's pack, so its id goes into the build.", context.Profile, context.Profile);
            }
            else if (packs.Count > 1)
            {
                context.Error($"It ships {packs.Count} Festival Packs ({string.Join(", ", packs.Select(p => p.Path))}). Ship one festival per profile.", context.Profile, context.Profile);
            }
        }

        /// <inheritdoc/>
        public override void CheckTogether(TogetherCheckContext context)
        {
            IEnumerable<(string Id, ContentProfile Profile)> festivals = context.Discoveries
                .SelectMany(discovery => Packs(discovery).Select(pack => (Id: Load(pack)?.Id, discovery.Profile)))
                .Where(festival => !string.IsNullOrEmpty(festival.Id));
            foreach (IGrouping<string, (string Id, ContentProfile Profile)> shared in festivals.GroupBy(f => f.Id).Where(g => g.Count() > 1))
            {
                string profiles = string.Join(", ", shared.Select(f => f.Profile.name));
                context.Error($"The festival '{shared.Key}' ships in more than one profile ({profiles}). Give each festival its own id.", null, shared.First().Profile);
            }
        }

        private static IEnumerable<DiscoveredAsset> Packs(DiscoveryResult discovery)
        {
            return discovery.Assets.Where(asset => typeof(FestivalPack).IsAssignableFrom(asset.Type));
        }

        private static FestivalPack Load(DiscoveredAsset asset)
        {
            return AssetDatabase.LoadAssetAtPath<FestivalPack>(asset.Path);
        }
    }
}
