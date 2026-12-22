using System;
using System.Collections.Generic;
using Unity.Loading;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>
    /// Finds, filters and loads the assets of an Indexed content type by key, through the content indexes of every
    /// registered directory, without loading assets it doesn't return. The indexes are merged in registration order: when
    /// two directories have the same key, the later one wins (a DLC or mod overriding base content) and a warning names
    /// both. Loaded assets stay cached until released, or until their directory goes. Dispose it when it's no longer
    /// needed; that releases everything it loaded. Override the entry overloads of Load, LoadAsync and Release to add
    /// caching, logging or checks; the key overloads go through them.
    /// </summary>
    /// <typeparam name="T">The Indexed content type; indexes of derived types are included.</typeparam>
    /// <example><code>
    /// using var weapons = new IndexedContentLoader&lt;Weapon&gt;();
    /// Weapon axe = weapons.Load("axe");
    /// foreach (ContentIndexEntry entry in weapons.Where&lt;WeaponCategory&gt;("category", c =&gt; c == WeaponCategory.Melee))
    /// {
    ///     Debug.Log(entry.GetValue&lt;string&gt;("weaponId"));
    /// }
    /// </code></example>
    public class IndexedContentLoader<T> : IDisposable, ITrackedLoader where T : ScriptableObject
    {
        private readonly IContentBackend m_FixedBackend;
        private readonly List<ContentIndex> m_Indexes = new List<ContentIndex>();
        private readonly List<bool[]> m_Shadowed = new List<bool[]>();
        private readonly List<ContentIndexEntry> m_Entries = new List<ContentIndexEntry>();
        private readonly Dictionary<object, ContentIndexEntry> m_BoxedLookup = new Dictionary<object, ContentIndexEntry>();
        private readonly Dictionary<LoadableObjectId, Loadable<T>> m_Loaded = new Dictionary<LoadableObjectId, Loadable<T>>();
        private object m_TypedLookup;
        private IContentBackend m_Subscribed;
        private bool m_Dirty = true;

        /// <summary>A loader of <typeparamref name="T"/> by key, from wherever content is now; it follows directories as they come and go.</summary>
        public IndexedContentLoader()
            : this(null)
        {
        }

        internal IndexedContentLoader(IContentBackend backend)
        {
            m_FixedBackend = backend;
            LoadTracking.Add(this);
        }

        void ITrackedLoader.GetLoaded(List<Object> loaded)
        {
            foreach (Loadable<T> loadable in m_Loaded.Values)
            {
                if (loadable.Status == LoadableStatus.Loaded)
                {
                    loaded.Add(loadable.Target);
                }
            }
        }

        /// <summary>Raised when the indexes may have changed (a directory came or went); found entries may be stale.</summary>
        public event Action Changed;

        /// <summary>The indexes in use, in priority order.</summary>
        public IReadOnlyList<ContentIndex> Indexes
        {
            get
            {
                Refresh();
                return m_Indexes;
            }
        }

        /// <summary>Every asset, with keys overridden by a later directory left out.</summary>
        public IReadOnlyList<ContentIndexEntry> All
        {
            get
            {
                Refresh();
                return m_Entries;
            }
        }

        /// <summary>How many assets there are, overridden keys counted once.</summary>
        public int Count => All.Count;

        /// <summary>Finds the asset with <paramref name="key"/>. Doesn't load anything.</summary>
        public bool TryFind<TKey>(TKey key, out ContentIndexEntry entry)
        {
            Refresh();
            if (!(m_TypedLookup is Dictionary<TKey, ContentIndexEntry> lookup))
            {
                lookup = new Dictionary<TKey, ContentIndexEntry>(m_BoxedLookup.Count);
                foreach (KeyValuePair<object, ContentIndexEntry> pair in m_BoxedLookup)
                {
                    if (pair.Key is TKey typed)
                    {
                        lookup[typed] = pair.Value;
                    }
                }

                m_TypedLookup = lookup;
            }

            return lookup.TryGetValue(key, out entry);
        }

        /// <summary>Loads the asset with <paramref name="key"/>, blocking. Throws when there's none.</summary>
        public T Load<TKey>(TKey key)
        {
            return Load(Find(key));
        }

        /// <summary>Loads the asset with <paramref name="key"/> without blocking. Throws when there's none.</summary>
        public Awaitable<T> LoadAsync<TKey>(TKey key)
        {
            return LoadAsync(Find(key));
        }

        /// <summary>Loads <paramref name="entry"/>'s asset, blocking; a second load returns the cached one.</summary>
        public virtual T Load(ContentIndexEntry entry)
        {
            ContentLoader.EnsureReady(Backend);
            if (m_Loaded.TryGetValue(entry.Id, out Loadable<T> cached))
            {
                return cached.Target;
            }

            var loadable = new Loadable<T>(entry.Id);
            return Keep(entry, loadable, loadable.Load());
        }

        /// <summary>Loads <paramref name="entry"/>'s asset without blocking; a second load returns the cached one.</summary>
        public virtual async Awaitable<T> LoadAsync(ContentIndexEntry entry)
        {
            if (!Backend.IsReady)
            {
                await ContentDirectories.WaitUntilReadyAsync();
            }

            if (m_Loaded.TryGetValue(entry.Id, out Loadable<T> cached))
            {
                return cached.Target;
            }

            var loadable = new Loadable<T>(entry.Id);
            T loaded = await loadable.LoadAsync();
            if (m_Loaded.TryGetValue(entry.Id, out cached))
            {
                // Loaded twice at once: keep the first, release this one.
                loadable.Release();
                return cached.Target;
            }

            return Keep(entry, loadable, loaded);
        }

        /// <summary>Releases <paramref name="entry"/>'s asset if this loader loaded it.</summary>
        public virtual void Release(ContentIndexEntry entry)
        {
            if (m_Loaded.Remove(entry.Id, out Loadable<T> loadable))
            {
                loadable.Release();
            }
        }

        /// <summary>Releases everything this loader loaded.</summary>
        public void ReleaseAll()
        {
            foreach (Loadable<T> loadable in m_Loaded.Values)
            {
                loadable.Release();
            }

            m_Loaded.Clear();
        }

        /// <summary>The assets whose value in <paramref name="column"/> matches. Throws when an index has no such column.</summary>
        public List<ContentIndexEntry> Where<TValue>(string column, Func<TValue, bool> predicate)
        {
            Refresh();
            var found = new List<ContentIndexEntry>();
            for (int i = 0; i < m_Indexes.Count; i++)
            {
                foreach (int entry in m_Indexes[i].Where(Column<TValue>(m_Indexes[i], column), predicate))
                {
                    if (!m_Shadowed[i][entry])
                    {
                        found.Add(new ContentIndexEntry(m_Indexes[i], entry));
                    }
                }
            }

            return found;
        }

        /// <summary>The assets whose values in two columns match. Throws when an index lacks a column.</summary>
        public List<ContentIndexEntry> Where<T1, T2>(string column1, string column2, Func<T1, T2, bool> predicate)
        {
            Refresh();
            var found = new List<ContentIndexEntry>();
            for (int i = 0; i < m_Indexes.Count; i++)
            {
                foreach (int entry in m_Indexes[i].Where(Column<T1>(m_Indexes[i], column1), Column<T2>(m_Indexes[i], column2), predicate))
                {
                    if (!m_Shadowed[i][entry])
                    {
                        found.Add(new ContentIndexEntry(m_Indexes[i], entry));
                    }
                }
            }

            return found;
        }

        /// <summary>Releases everything this loader loaded and stops following directory changes.</summary>
        public void Dispose()
        {
            ReleaseAll();
            LoadTracking.Remove(this);
            if (m_Subscribed != null)
            {
                m_Subscribed.Changed -= OnChanged;
                m_Subscribed = null;
            }

            m_Dirty = true;
        }

        private IContentBackend Backend
        {
            get
            {
                IContentBackend backend = m_FixedBackend ?? ContentBackends.Current;
                if (backend != m_Subscribed)
                {
                    if (m_Subscribed != null)
                    {
                        m_Subscribed.Changed -= OnChanged;
                    }

                    backend.Changed += OnChanged;
                    m_Subscribed = backend;
                    m_Dirty = true;
                }

                return backend;
            }
        }

        private ContentIndexEntry Find<TKey>(TKey key)
        {
            if (!TryFind(key, out ContentIndexEntry entry))
            {
                throw new KeyNotFoundException($"Content Toolchain: no {typeof(T).Name} has the key '{key}'. Check the key, and that the directory holding it is registered.");
            }

            return entry;
        }

        private T Keep(ContentIndexEntry entry, Loadable<T> loadable, T loaded)
        {
            if (loaded == null)
            {
                loadable.Release();
                throw new InvalidOperationException($"Content Toolchain: couldn't load {entry} as {typeof(T).Name}. Its directory may have been unregistered.");
            }

            m_Loaded[entry.Id] = loadable;
            return loaded;
        }

        private static ContentIndexColumn<TValue> Column<TValue>(ContentIndex index, string column)
        {
            if (!index.TryGetColumn(column, out ContentIndexColumn<TValue> found))
            {
                throw new ArgumentException($"Content Toolchain: the index '{index.name}' has no {typeof(TValue).Name} column '{column}'. Choose the field as a value in its content profile, and rebuild.");
            }

            return found;
        }

        private void Refresh()
        {
            IContentBackend backend = Backend;
            if (!m_Dirty)
            {
                return;
            }

            m_Dirty = false;
            m_Indexes.Clear();
            m_Shadowed.Clear();
            m_Entries.Clear();
            m_BoxedLookup.Clear();
            m_TypedLookup = null;
            backend.GetIndexes(typeof(T), m_Indexes);
            foreach (ContentIndex index in m_Indexes)
            {
                m_Shadowed.Add(new bool[index.Count]);
                ContentIndexColumn key = index.Columns[0];
                for (int entry = 0; entry < index.Count; entry++)
                {
                    object value = key.GetBoxed(entry);
                    var current = new ContentIndexEntry(index, entry);
                    if (m_BoxedLookup.TryGetValue(value, out ContentIndexEntry earlier))
                    {
                        m_Shadowed[m_Indexes.IndexOf(earlier.Index)][earlier.Entry] = true;
                        Debug.LogWarning($"Content Toolchain: the key '{value}' of {typeof(T).Name} is in both '{earlier.Index.name}' and '{index.name}'; '{index.name}', registered later, is used.");
                    }

                    m_BoxedLookup[value] = current;
                }
            }

            var visible = new HashSet<LoadableObjectId>();
            for (int i = 0; i < m_Indexes.Count; i++)
            {
                for (int entry = 0; entry < m_Indexes[i].Count; entry++)
                {
                    if (!m_Shadowed[i][entry])
                    {
                        m_Entries.Add(new ContentIndexEntry(m_Indexes[i], entry));
                        visible.Add(m_Indexes[i].GetId(entry));
                    }
                }
            }

            // Release what came from directories that are gone, or was overridden since.
            var stale = new List<LoadableObjectId>();
            foreach (LoadableObjectId id in m_Loaded.Keys)
            {
                if (!visible.Contains(id))
                {
                    stale.Add(id);
                }
            }

            foreach (LoadableObjectId id in stale)
            {
                m_Loaded.Remove(id, out Loadable<T> loadable);
                loadable.Release();
            }
        }

        private void OnChanged()
        {
            m_Dirty = true;
            if (m_Loaded.Count > 0)
            {
                // A directory may be leaving: release what came from it now, before Unity unregisters it.
                Refresh();
            }

            Changed?.Invoke();
        }
    }
}
