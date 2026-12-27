using Unity.Loading;

namespace ContentToolchain
{
    /// <summary>
    /// One asset in an <see cref="IndexedContentLoader{T}"/>: the index that lists it and its position there. The loader
    /// merges the indexes of every registered directory, so an entry has to say which index it's in.
    /// </summary>
    public readonly struct ContentIndexEntry
    {
        internal ContentIndexEntry(ContentIndex index, int entry)
        {
            Index = index;
            Entry = entry;
        }

        /// <summary>The index listing the asset.</summary>
        public ContentIndex Index { get; }

        /// <summary>The asset's position in <see cref="Index"/>.</summary>
        public int Entry { get; }

        /// <summary>The id to load the asset with.</summary>
        public LoadableObjectId Id => Index.GetId(Entry);

        /// <summary>The asset's value in <paramref name="column"/>; throws when the index has no such column of that type.</summary>
        public TValue GetValue<TValue>(string column)
        {
            return Index.GetColumn<TValue>(column)[Entry];
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            return $"{Index.name}[{Entry}]";
        }
    }
}
