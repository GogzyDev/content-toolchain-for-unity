using System;
using System.Collections.Generic;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// The roots of one type, kept up to date as content directories come and go (DLC arriving, mods unloaded), so each
    /// type of content gets its own treatment: derive from it and override <see cref="Prepare"/> to sort, filter or
    /// validate the roots once per change instead of on every use. Dispose it when it's no longer needed.
    /// </summary>
    /// <typeparam name="T">The root type; roots of derived types are included.</typeparam>
    public class ContentLoader<T> : IDisposable where T : ScriptableObject
    {
        private readonly IContentBackend m_FixedBackend;
        private readonly List<T> m_Roots = new List<T>();
        private IContentBackend m_Subscribed;
        private bool m_Dirty = true;

        /// <summary>A loader of <typeparamref name="T"/> roots, from wherever content is now; it follows directories as they come and go.</summary>
        public ContentLoader()
            : this(null)
        {
        }

        internal ContentLoader(IContentBackend backend)
        {
            m_FixedBackend = backend;
        }

        /// <summary>Raised when the roots may have changed; read <see cref="Roots"/> again.</summary>
        public event Action Changed;

        /// <summary>The roots, prepared by <see cref="Prepare"/>.</summary>
        public IReadOnlyList<T> Roots
        {
            get
            {
                IContentBackend backend = Backend;
                if (m_Dirty)
                {
                    m_Dirty = false;
                    m_Roots.Clear();
                    backend.GetRootAssets(m_Roots);
                    Prepare(m_Roots);
                }

                return m_Roots;
            }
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

        /// <summary>Stops following directory changes and forgets the roots. Roots are loaded with their directory, so nothing is released.</summary>
        public void Dispose()
        {
            if (m_Subscribed != null)
            {
                m_Subscribed.Changed -= OnChanged;
                m_Subscribed = null;
            }

            m_Roots.Clear();
            m_Dirty = true;
        }

        /// <summary>
        /// Called with the roots after each change, before anyone reads them. Sort, filter or check them here; the base
        /// version sorts by name, so the order doesn't depend on registration order.
        /// </summary>
        protected virtual void Prepare(List<T> roots)
        {
            roots.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }

        private void OnChanged()
        {
            m_Dirty = true;
            Changed?.Invoke();
        }
    }
}
