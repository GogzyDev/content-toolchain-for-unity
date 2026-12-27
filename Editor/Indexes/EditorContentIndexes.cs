using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>
    /// Content indexes made in memory from the project's assets, so Play mode can use Indexed types without a content
    /// build and get the same answers. Each is made on first use and kept until an asset or a profile changes, saved or
    /// not.
    /// </summary>
    internal static partial class EditorContentIndexes
    {
        private static readonly Dictionary<(EntityId Profile, Type Type), ContentIndex> s_Cache = new Dictionary<(EntityId, Type), ContentIndex>();

        /// <summary>
        /// The index of <paramref name="type"/> in <paramref name="profile"/>, or null when the profile doesn't index the
        /// type or its index can't be made (the profile's checks say why).
        /// </summary>
        public static ContentIndex Get(ContentProfile profile, Type type)
        {
            if (s_Cache.TryGetValue((profile.GetEntityId(), type), out ContentIndex cached) && cached != null)
            {
                return cached;
            }

            ContentType entry = profile.ContentTypes.FirstOrDefault(t => t.Mode == ContentTypeMode.Indexed && t.Type == type);
            if (entry.Type == null)
            {
                return null;
            }

            List<string> paths = profile.Discover().Assets.Where(a => a.ContentType.Type == type).Select(a => a.Path).ToList();
            ContentIndexGenerator.Result result = ContentIndexGenerator.Generate(entry, paths);
            if (result.Index == null)
            {
                return null;
            }

            result.Index.name = $"{profile.BuildName} {result.Index.name}";
            result.Index.hideFlags = HideFlags.HideAndDontSave;
            s_Cache[(profile.GetEntityId(), type)] = result.Index;
            return result.Index;
        }

        /// <summary>Forgets every index, so the next use makes it again.</summary>
        public static void Clear()
        {
            foreach (ContentIndex index in s_Cache.Values)
            {
                if (index != null)
                {
                    Object.DestroyImmediate(index);
                }
            }

            s_Cache.Clear();
        }

        [OnCodeLoaded]
        private static void OnCodeLoaded()
        {
            EditorApplication.projectChanged += Clear;
            ObjectChangeEvents.changesPublished += OnChangesPublished;
        }

        [OnCodeUnloading]
        private static void OnCodeUnloading()
        {
            EditorApplication.projectChanged -= Clear;
            ObjectChangeEvents.changesPublished -= OnChangesPublished;
            Clear();
        }

        private static void OnChangesPublished(ref ObjectChangeEventStream stream)
        {
            if (s_Cache.Count > 0)
            {
                Clear();
            }
        }
    }
}
