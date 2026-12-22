using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContentToolchain.Samples.Extending
{
    /// <summary>
    /// An <see cref="IndexedContentLoader{T}"/> that keeps at most <see cref="Capacity"/> lanterns loaded: loading one
    /// more releases the one used longest ago. The pattern suits content that's cheap to list and costly to hold, such
    /// as portraits or level previews. It overrides the three virtual methods and leaves the caching to the base class.
    /// </summary>
    public sealed class LimitedLanternLoader : IndexedContentLoader<FestivalLantern>
    {
        // Most recently used last.
        private readonly List<ContentIndexEntry> m_Used = new List<ContentIndexEntry>();

        /// <summary>Creates a loader that holds at most <paramref name="capacity"/> lanterns.</summary>
        public LimitedLanternLoader(int capacity)
        {
            Capacity = Mathf.Max(1, capacity);

            // When a directory goes away, the base class releases what came from it; forget those here too.
            Changed += () => m_Used.RemoveAll(used => !All.Any(entry => entry.Id.Equals(used.Id)));
        }

        /// <summary>The most lanterns it keeps loaded.</summary>
        public int Capacity { get; }

        /// <summary>The loaded lanterns, used longest ago first.</summary>
        public IReadOnlyList<ContentIndexEntry> Loaded => m_Used;

        /// <inheritdoc/>
        public override FestivalLantern Load(ContentIndexEntry entry)
        {
            FestivalLantern lantern = base.Load(entry);
            Use(entry);
            return lantern;
        }

        /// <inheritdoc/>
        public override async Awaitable<FestivalLantern> LoadAsync(ContentIndexEntry entry)
        {
            FestivalLantern lantern = await base.LoadAsync(entry);
            Use(entry);
            return lantern;
        }

        /// <inheritdoc/>
        public override void Release(ContentIndexEntry entry)
        {
            m_Used.RemoveAll(used => used.Id.Equals(entry.Id));
            base.Release(entry);
        }

        private void Use(ContentIndexEntry entry)
        {
            m_Used.RemoveAll(used => used.Id.Equals(entry.Id));
            m_Used.Add(entry);
            while (m_Used.Count > Capacity)
            {
                Release(m_Used[0]);
            }
        }
    }
}
