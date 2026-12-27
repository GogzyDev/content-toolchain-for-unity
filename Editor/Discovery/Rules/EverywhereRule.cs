using System;

namespace ContentToolchain
{
    /// <summary>
    /// Every asset of the profile's content types in the project, in Assets and Packages. A new profile's default:
    /// creating an asset of a content type is enough to ship it.
    /// </summary>
    [Serializable]
    public sealed class EverywhereRule : DiscoveryRule
    {
        /// <inheritdoc/>
        public override string Description => "Every asset of the content types in the project.";

        /// <inheritdoc/>
        public override void Discover(DiscoveryContext context)
        {
            foreach (string path in context.FindAssets())
            {
                context.Add(path);
            }
        }
    }
}
