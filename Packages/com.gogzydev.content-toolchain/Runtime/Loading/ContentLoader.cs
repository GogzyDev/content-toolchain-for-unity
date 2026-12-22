using System;
using System.Collections.Generic;
using Unity.Loading;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>
    /// The default <see cref="IContentLoader"/>: roots and indexes from the registered content directories, or from the
    /// project in editor Play mode with project content. Create one anywhere with <c>new ContentLoader()</c>; it picks
    /// where content comes from by itself. Override its methods to add caching, logging or checks of your own.
    /// </summary>
    public class ContentLoader : IContentLoader, ITrackedLoader
    {
        private readonly IContentBackend m_Backend;

        // What Load handed out, to report in the Loaded Content window; callers release it themselves.
        private readonly List<Func<Object>> m_Handed = new List<Func<Object>>();

        /// <summary>A loader that takes content from wherever it is now: the registered directories, or the project in editor Play mode with project content.</summary>
        public ContentLoader()
            : this(null)
        {
        }

        internal ContentLoader(IContentBackend backend)
        {
            m_Backend = backend;
        }

        internal IContentBackend Backend => m_Backend ?? ContentBackends.Current;

        void ITrackedLoader.GetLoaded(List<Object> loaded)
        {
            lock (m_Handed)
            {
                foreach (Func<Object> target in m_Handed)
                {
                    Object obj = target();
                    if (obj != null)
                    {
                        loaded.Add(obj);
                    }
                }

                m_Handed.RemoveAll(target => target() == null);
            }
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private void Track<T>(Loadable<T> loadable) where T : Object
        {
            lock (m_Handed)
            {
                m_Handed.Add(() => loadable.Status == LoadableStatus.Loaded ? loadable.Target : null);
            }

            LoadTracking.Add(this);
        }

        /// <inheritdoc/>
        public virtual IReadOnlyList<T> GetRootAssets<T>() where T : Object
        {
            var roots = new List<T>();
            Backend.GetRootAssets(roots);
            return roots;
        }

        /// <inheritdoc/>
        public virtual IReadOnlyList<ContentIndex> GetIndexes(Type contentType)
        {
            var indexes = new List<ContentIndex>();
            Backend.GetIndexes(contentType, indexes);
            return indexes;
        }

        /// <inheritdoc/>
        public virtual Loadable<T> Load<T>(LoadableObjectId id) where T : Object
        {
            EnsureReady(Backend);
            var loadable = new Loadable<T>(id);
            T loaded = loadable.Load();
            if (loaded == null)
            {
                loadable.Release();
                throw new InvalidOperationException($"Content Toolchain: couldn't load {id} as {typeof(T).Name}. It isn't in a registered content directory, or it isn't a {typeof(T).Name}.");
            }

            Track(loadable);
            return loadable;
        }

        /// <inheritdoc/>
        public virtual async Awaitable<Loadable<T>> LoadAsync<T>(LoadableObjectId id) where T : Object
        {
            if (!Backend.IsReady)
            {
                await ContentDirectories.WaitUntilReadyAsync();
            }

            var loadable = new Loadable<T>(id);
            T loaded = await loadable.LoadAsync();
            if (loaded == null)
            {
                loadable.Release();
                throw new InvalidOperationException($"Content Toolchain: couldn't load {id} as {typeof(T).Name}. It isn't in a registered content directory, or it isn't a {typeof(T).Name}.");
            }

            Track(loadable);
            return loadable;
        }

        /// <summary>Throws, saying what to do, when <paramref name="backend"/> can't load synchronously yet.</summary>
        internal static void EnsureReady(IContentBackend backend)
        {
            if (!backend.IsReady)
            {
                string why = ContentDirectories.IsWaitingForStart
                    ? "the startup mode is Manual and ContentDirectories.StartAsync() hasn't been called"
                    : "startup hasn't registered the shipped content directories yet";
                throw new InvalidOperationException($"Content Toolchain: can't load synchronously yet: {why}. Await ContentDirectories.WaitUntilReadyAsync() first, or use LoadAsync.");
            }
        }
    }
}
