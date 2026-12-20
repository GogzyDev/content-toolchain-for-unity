using System;
using UnityEditor.Search;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Assets of the content types that a Unity Search query returns, such as <c>p: dir:Weapons damage&gt;10</c>. Results
    /// come from Unity's search index, as in the Search window, so an asset created a moment ago may show up a little
    /// later.
    /// </summary>
    [Serializable]
    public sealed class SearchQueryRule : DiscoveryRule
    {
        [Tooltip("A Unity Search query, as typed in the Search window. Results that aren't assets of the content types are skipped.")]
        [SerializeField] private string m_Query = "p: ";

        public override string Description => "Assets of the content types that a Unity Search query returns.";

        /// <summary>The query.</summary>
        public string Query => m_Query;

        public override void Discover(DiscoveryContext context)
        {
            if (string.IsNullOrWhiteSpace(m_Query) || m_Query.Trim() == "p:")
            {
                context.Error("the query is empty. Enter one, as in the Search window.");
                return;
            }

            foreach (SearchItem item in SearchService.Request(m_Query, SearchFlags.Synchronous))
            {
                string path = SearchUtils.GetAssetPath(item);
                if (context.Accepts(path))
                {
                    context.Add(path, "matches the query");
                }
            }
        }

        internal void SetQuery(string query)
        {
            m_Query = query;
        }
    }
}
