using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>
    /// Where loaders find roots and indexes: the registered content directories, or in editor Play mode the project
    /// itself. Loaders talk only to this, so their code is the same everywhere.
    /// </summary>
    internal interface IContentBackend
    {
        /// <summary>Raised when roots or indexes may have changed: a directory came or went, or project content changed.</summary>
        event Action Changed;

        /// <summary>True when content can be loaded; false while startup hasn't registered the shipped directories.</summary>
        bool IsReady { get; }

        /// <summary>Adds the roots of type <typeparamref name="T"/>, derived types included.</summary>
        void GetRootAssets<T>(List<T> roots) where T : Object;

        /// <summary>
        /// Adds the indexes of <paramref name="contentType"/> and its derived types, in priority order: a key in a later
        /// index overrides the same key in an earlier one.
        /// </summary>
        void GetIndexes(Type contentType, List<ContentIndex> indexes);
    }

    /// <summary>Picks the backend loaders use, so code creates loaders the same way in the editor and in a player.</summary>
    internal static class ContentBackends
    {
        /// <summary>The project backend, set by the editor assembly; null in players.</summary>
        internal static IContentBackend Project { get; set; }

        /// <summary>The project in the editor (outside Play mode, or with project content), the directories otherwise.</summary>
        public static IContentBackend Current
        {
            get
            {
#if UNITY_EDITOR
                if (Project != null && (!Application.isPlaying || ContentDirectories.UsesProjectContent))
                {
                    return Project;
                }
#endif
                return DirectoriesBackend.Instance;
            }
        }
    }

    /// <summary>Roots and indexes of the registered content directories, in registration order.</summary>
    internal sealed class DirectoriesBackend : IContentBackend
    {
        public static readonly DirectoriesBackend Instance = new DirectoriesBackend();

        private DirectoriesBackend()
        {
            ContentDirectories.Added += _ => Changed?.Invoke();
            ContentDirectories.Removed += _ => Changed?.Invoke();
        }

        public event Action Changed;

        public bool IsReady => ContentDirectories.IsReady;

        public void GetRootAssets<T>(List<T> roots) where T : Object
        {
            foreach (ContentDirectory directory in ContentDirectories.Registered)
            {
                foreach (Object root in Unity.Loading.ContentLoadManager.GetRootAssets(directory.Handle))
                {
                    if (root is T typed)
                    {
                        roots.Add(typed);
                    }
                }
            }
        }

        public void GetIndexes(Type contentType, List<ContentIndex> indexes)
        {
            foreach (ContentDirectory directory in ContentDirectories.Registered)
            {
                foreach (ContentIndex index in Unity.Loading.ContentLoadManager.GetRootAssets<ContentIndex>(directory.Handle))
                {
                    if (index.ContentType != null && contentType.IsAssignableFrom(index.ContentType))
                    {
                        indexes.Add(index);
                    }
                }
            }
        }
    }
}
