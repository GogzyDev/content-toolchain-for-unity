using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>Assets of the content types that carry asset labels (set in the Inspector's asset label menu).</summary>
    [Serializable]
    public sealed class LabelsRule : DiscoveryRule
    {
        /// <summary>Whether an asset needs any of the labels or all of them.</summary>
        public enum Match
        {
            /// <summary>The asset has at least one of the labels.</summary>
            Any = 0,

            /// <summary>The asset has every label.</summary>
            All = 1,
        }

        [Tooltip("Asset labels, matched without regard to case.")]
        [SerializeField] private List<string> m_Labels = new List<string>();

        [Tooltip("Any: an asset with at least one of the labels. All: only assets with every label.")]
        [SerializeField] private Match m_Match = Match.Any;

        /// <inheritdoc/>
        public override string Description => "Assets of the content types with asset labels.";

        /// <summary>The labels.</summary>
        public IReadOnlyList<string> Labels => m_Labels;

        /// <summary>Whether an asset needs any of the labels or all of them.</summary>
        public Match LabelMatch => m_Match;

        /// <inheritdoc/>
        public override void Discover(DiscoveryContext context)
        {
            List<string> labels = m_Labels.Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (labels.Count == 0)
            {
                context.Error("no labels. Add a label, or remove the rule.");
                return;
            }

            foreach (string path in context.FindAssets())
            {
                var assetLabels = new HashSet<string>(AssetDatabase.GetLabels(AssetDatabase.GUIDFromAssetPath(path)), StringComparer.OrdinalIgnoreCase);
                List<string> matched = labels.Where(assetLabels.Contains).ToList();
                if (m_Match == Match.Any ? matched.Count > 0 : matched.Count == labels.Count)
                {
                    context.Add(path, "labelled " + string.Join(", ", matched));
                }
            }
        }

        internal List<string> EditableLabels => m_Labels;

        internal void SetMatch(Match match)
        {
            m_Match = match;
        }
    }
}
