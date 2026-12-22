using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>Hand-picked assets, for example the few a demo ships out of a full game's content.</summary>
    [Serializable]
    public sealed class AssetListRule : DiscoveryRule
    {
        [Tooltip("Assets of the content types. Only main assets can be content, not sub-assets.")]
        [SerializeField] private List<ScriptableObject> m_Assets = new List<ScriptableObject>();

        /// <inheritdoc/>
        public override string Description => "Hand-picked assets.";

        /// <summary>The listed assets.</summary>
        public IReadOnlyList<ScriptableObject> Assets => m_Assets;

        /// <inheritdoc/>
        public override void Discover(DiscoveryContext context)
        {
            if (m_Assets.Count == 0)
            {
                context.Error("no assets listed. Add assets, or remove the rule.");
            }

            var seen = new HashSet<ScriptableObject>();
            foreach (ScriptableObject asset in m_Assets)
            {
                if (asset == null)
                {
                    context.Warning("an asset entry is empty.");
                }
                else if (!AssetDatabase.IsMainAsset(asset))
                {
                    context.Error($"'{asset.name}' is a sub-asset; only main assets can be content.");
                }
                else if (!seen.Add(asset))
                {
                    context.Warning($"'{asset.name}' is listed twice.");
                }
                else
                {
                    context.Add(AssetDatabase.GetAssetPath(asset), "listed");
                }
            }
        }

        internal List<ScriptableObject> EditableAssets => m_Assets;
    }
}
