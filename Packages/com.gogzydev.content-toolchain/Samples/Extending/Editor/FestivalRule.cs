using System;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain.Samples.Extending
{
    /// <summary>
    /// A discovery rule that takes the assets of one festival, by what they say about themselves
    /// (<see cref="IFestivalContent"/>) instead of where they are: the festivals' content can share folders, and moving
    /// an asset doesn't move it to another profile. Add it to a profile from the Include list's add menu.
    /// </summary>
    /// <remarks>
    /// It loads every candidate to read its festival, which is fine for a few hundred assets. For more, read something
    /// cheaper, such as asset labels or the importer's user data.
    /// </remarks>
    [Serializable]
    public sealed class FestivalRule : DiscoveryRule
    {
        [Tooltip("The id of the festival whose assets this rule takes, as the Festival Pack's Id.")]
        [SerializeField] private string m_Festival;

        /// <summary>The id of the festival whose assets this rule takes.</summary>
        public string Festival => m_Festival;

        /// <inheritdoc/>
        public override string Description => string.IsNullOrEmpty(m_Festival)
            ? "Assets of one festival, wherever they are."
            : $"Assets of the festival '{m_Festival}', wherever they are.";

        /// <inheritdoc/>
        public override void Discover(DiscoveryContext context)
        {
            if (string.IsNullOrEmpty(m_Festival))
            {
                context.Error("Set the festival id this rule takes, such as 'harvest'.");
                return;
            }

            foreach (string path in context.FindAssets())
            {
                if (AssetDatabase.LoadMainAssetAtPath(path) is IFestivalContent content && content.Festival == m_Festival)
                {
                    context.Add(path, m_Festival);
                }
            }
        }
    }
}
