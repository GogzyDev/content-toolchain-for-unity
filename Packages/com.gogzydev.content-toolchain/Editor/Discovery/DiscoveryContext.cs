using System;
using System.Collections.Generic;
using UnityEditor;

namespace ContentToolchain
{
    /// <summary>
    /// What a <see cref="DiscoveryRule"/> works with while it runs: the types it looks for, a search for candidates,
    /// and where it adds the assets it finds and reports problems. One context per rule per discovery.
    /// </summary>
    public sealed class DiscoveryContext
    {
        private readonly Action<string, string> m_Add;
        private readonly Action<CheckSeverity, string> m_Report;

        internal DiscoveryContext(ContentProfile profile, DiscoveryRule rule, bool isExclude, IReadOnlyList<Type> types,
            Action<string, string> add, Action<CheckSeverity, string> report)
        {
            Profile = profile;
            Rule = rule;
            IsExclude = isExclude;
            Types = types;
            m_Add = add;
            m_Report = report;
        }

        /// <summary>The profile being discovered.</summary>
        public ContentProfile Profile { get; }

        /// <summary>The rule this context belongs to.</summary>
        public DiscoveryRule Rule { get; }

        /// <summary>True when the rule is in the profile's Exclude list: the assets it adds are left out.</summary>
        public bool IsExclude { get; }

        /// <summary>
        /// The types this rule looks for: the profile's valid content types, narrowed by the rule's
        /// <see cref="DiscoveryRule.OnlyTypes"/>. Assets of derived types match too.
        /// </summary>
        public IReadOnlyList<Type> Types { get; }

        /// <summary>
        /// Paths of the main assets of <see cref="Types"/> (derived types included), in the given project folders and
        /// their subfolders, or in the whole project (Assets and Packages) when <paramref name="folders"/> is null.
        /// Sorted by path.
        /// </summary>
        public IReadOnlyList<string> FindAssets(IEnumerable<string> folders = null)
        {
            return AssetSearch.FindMainAssets(Types, folders);
        }

        /// <summary>Whether the asset at <paramref name="assetPath"/> is a main asset of one of <see cref="Types"/>.</summary>
        public bool Accepts(string assetPath)
        {
            Type mainType = string.IsNullOrEmpty(assetPath) ? null : AssetDatabase.GetMainAssetTypeAtPath(assetPath);
            return mainType != null && AssetSearch.IsOfAny(mainType, Types);
        }

        /// <summary>
        /// Adds the asset at <paramref name="assetPath"/>, with why the rule picked it (shown in the profile's preview,
        /// for example "in Assets/Content"). An asset that isn't accepted (see <see cref="Accepts"/>) is ignored with a
        /// warning. Adding an asset twice keeps both reasons.
        /// </summary>
        public void Add(string assetPath, string reason = null)
        {
            m_Add(assetPath, reason);
        }

        /// <summary>Reports a problem with the rule's setup that must stop a build, such as no folders to search.</summary>
        public void Error(string message)
        {
            m_Report(CheckSeverity.Error, message);
        }

        /// <summary>Reports a problem with the rule's setup that doesn't stop a build, such as an empty list entry.</summary>
        public void Warning(string message)
        {
            m_Report(CheckSeverity.Warning, message);
        }
    }
}
