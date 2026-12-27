using System;
using System.Collections;
using System.Collections.Generic;

namespace ContentToolchain
{
    /// <summary>
    /// Entries of a <see cref="ContentIndex"/> that matched a query, in entry order. Narrow it further with
    /// <see cref="Where{T}"/>; enumerating it with <c>foreach</c> doesn't allocate.
    /// </summary>
    public sealed class ContentIndexSelection : IReadOnlyList<int>
    {
        private readonly List<int> m_Entries;

        internal ContentIndexSelection(ContentIndex index, List<int> entries)
        {
            Index = index;
            m_Entries = entries;
        }

        /// <summary>The index the entries belong to.</summary>
        public ContentIndex Index { get; }

        /// <summary>How many entries matched.</summary>
        public int Count => m_Entries.Count;

        /// <summary>The entry at <paramref name="position"/> in the selection.</summary>
        public int this[int position] => m_Entries[position];

        /// <summary>The entries of this selection whose value in <paramref name="column"/> matches <paramref name="predicate"/>.</summary>
        public ContentIndexSelection Where<T>(ContentIndexColumn<T> column, Func<T, bool> predicate)
        {
            Index.CheckColumn(column);
            var matches = new List<int>();
            foreach (int entry in m_Entries)
            {
                if (predicate(column[entry]))
                {
                    matches.Add(entry);
                }
            }

            return new ContentIndexSelection(Index, matches);
        }

        /// <summary>The entries of this selection whose values in two columns match <paramref name="predicate"/>.</summary>
        public ContentIndexSelection Where<T1, T2>(ContentIndexColumn<T1> first, ContentIndexColumn<T2> second, Func<T1, T2, bool> predicate)
        {
            Index.CheckColumn(first);
            Index.CheckColumn(second);
            var matches = new List<int>();
            foreach (int entry in m_Entries)
            {
                if (predicate(first[entry], second[entry]))
                {
                    matches.Add(entry);
                }
            }

            return new ContentIndexSelection(Index, matches);
        }

        /// <summary>Enumerates the entries without allocating.</summary>
        public List<int>.Enumerator GetEnumerator()
        {
            return m_Entries.GetEnumerator();
        }

        IEnumerator<int> IEnumerable<int>.GetEnumerator()
        {
            return GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
