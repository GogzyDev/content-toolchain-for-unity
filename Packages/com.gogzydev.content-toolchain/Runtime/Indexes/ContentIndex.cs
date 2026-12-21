using System;
using System.Collections.Generic;
using Unity.Loading;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Finds and filters the assets of one Indexed content type without loading them. A content build generates one per
    /// Indexed type and ships it as the type's only root, so registering a content directory loads the index, not the
    /// assets. Each entry has the asset's key, its <see cref="LoadableObjectId"/> and the values copied from the fields
    /// chosen in the profile; load an entry with <c>new Loadable&lt;T&gt;(index.GetId(entry))</c>.
    /// </summary>
    /// <remarks>
    /// Values are stored in typed columns, so lookups and queries don't box or allocate per entry. The key lookup builds
    /// a dictionary the first time it's used.
    /// </remarks>
    /// <example><code>
    /// ContentIndexColumn&lt;WeaponCategory&gt; category = index.GetColumn&lt;WeaponCategory&gt;("category");
    /// foreach (int entry in index.Where(category, c =&gt; c == WeaponCategory.Melee))
    /// {
    ///     Weapon weapon = new Loadable&lt;Weapon&gt;(index.GetId(entry)).Load();
    /// }
    /// </code></example>
    public sealed class ContentIndex : ScriptableObject
    {
        [SerializeField] private string m_ContentTypeName;
        [SerializeField] private string m_KeyColumn;
        [SerializeField] private List<LoadableObjectId> m_Ids = new List<LoadableObjectId>();
        [SerializeReference] private List<ContentIndexColumn> m_Columns = new List<ContentIndexColumn>();

        [NonSerialized] private object m_Lookup;
        [NonSerialized] private Type m_ContentType;

        /// <summary>The content type whose assets the index lists; null if the type no longer exists.</summary>
        public Type ContentType => m_ContentType ??= string.IsNullOrEmpty(m_ContentTypeName) ? null : Type.GetType(m_ContentTypeName);

        /// <summary>How many assets the index lists.</summary>
        public int Count => m_Ids.Count;

        /// <summary>The name of the key column.</summary>
        public string KeyColumn => m_KeyColumn;

        /// <summary>Every column: the key first, then the values.</summary>
        public IReadOnlyList<ContentIndexColumn> Columns => m_Columns;

        /// <summary>The id to load <paramref name="entry"/>'s asset with, for example with <c>new Loadable&lt;T&gt;(id)</c>.</summary>
        public LoadableObjectId GetId(int entry)
        {
            return m_Ids[entry];
        }

        /// <summary>The column named <paramref name="name"/>, typed. Throws when there's none, or its values aren't <typeparamref name="T"/>.</summary>
        public ContentIndexColumn<T> GetColumn<T>(string name)
        {
            if (TryGetColumn(name, out ContentIndexColumn<T> column))
            {
                return column;
            }

            ContentIndexColumn other = FindColumn(name);
            throw new ArgumentException(other == null
                ? $"The content index of {TypeName} has no column '{name}'. Its columns: {string.Join(", ", ColumnNames())}. Choose the field as a value in the content profile, or mark it with [ContentIndexValue]."
                : $"The column '{name}' of the content index of {TypeName} holds {other.ValueType.Name} values, not {typeof(T).Name}.");
        }

        /// <summary>Gets the column named <paramref name="name"/> if there is one and its values are <typeparamref name="T"/>.</summary>
        public bool TryGetColumn<T>(string name, out ContentIndexColumn<T> column)
        {
            column = FindColumn(name) as ContentIndexColumn<T>;
            return column != null;
        }

        /// <summary>Finds the entry whose key is <paramref name="key"/>. Throws when the key column doesn't hold <typeparamref name="TKey"/> values.</summary>
        public bool TryFind<TKey>(TKey key, out int entry)
        {
            if (!(m_Lookup is Dictionary<TKey, int> lookup))
            {
                ContentIndexColumn<TKey> keys = GetColumn<TKey>(m_KeyColumn);
                lookup = new Dictionary<TKey, int>(keys.Count);
                for (int i = 0; i < keys.Count; i++)
                {
                    if (keys[i] != null)
                    {
                        lookup[keys[i]] = i;
                    }
                }

                m_Lookup = lookup;
            }

            if (key == null)
            {
                entry = -1;
                return false;
            }

            if (lookup.TryGetValue(key, out entry))
            {
                return true;
            }

            entry = -1;
            return false;
        }

        /// <summary>Every entry, to narrow down with <see cref="ContentIndexSelection.Where{T}"/>.</summary>
        public ContentIndexSelection All()
        {
            var entries = new List<int>(Count);
            for (int i = 0; i < Count; i++)
            {
                entries.Add(i);
            }

            return new ContentIndexSelection(this, entries);
        }

        /// <summary>The entries whose value in <paramref name="column"/> matches <paramref name="predicate"/>.</summary>
        public ContentIndexSelection Where<T>(ContentIndexColumn<T> column, Func<T, bool> predicate)
        {
            return All().Where(column, predicate);
        }

        /// <summary>The entries whose values in two columns match <paramref name="predicate"/>.</summary>
        public ContentIndexSelection Where<T1, T2>(ContentIndexColumn<T1> first, ContentIndexColumn<T2> second, Func<T1, T2, bool> predicate)
        {
            return All().Where(first, second, predicate);
        }

        internal void Initialize(Type contentType, string keyColumn)
        {
            m_ContentTypeName = $"{contentType.FullName}, {contentType.Assembly.GetName().Name}";
            m_ContentType = contentType;
            m_KeyColumn = keyColumn;
        }

        internal void AddColumn(ContentIndexColumn column)
        {
            m_Columns.Add(column);
            m_Lookup = null;
        }

        internal void AddEntry(LoadableObjectId id, IReadOnlyList<object> values)
        {
            m_Ids.Add(id);
            for (int i = 0; i < m_Columns.Count; i++)
            {
                m_Columns[i].AddBoxed(values[i]);
            }

            m_Lookup = null;
        }

        internal void CheckColumn(ContentIndexColumn column)
        {
            if (column == null || !m_Columns.Contains(column))
            {
                throw new ArgumentException($"The column '{column?.Name}' belongs to another content index. Get it from this index with GetColumn.");
            }
        }

        private ContentIndexColumn FindColumn(string name)
        {
            foreach (ContentIndexColumn column in m_Columns)
            {
                if (column != null && column.Name == name)
                {
                    return column;
                }
            }

            return null;
        }

        private IEnumerable<string> ColumnNames()
        {
            foreach (ContentIndexColumn column in m_Columns)
            {
                yield return column?.Name;
            }
        }

        private string TypeName => ContentType?.Name ?? m_ContentTypeName;
    }
}
