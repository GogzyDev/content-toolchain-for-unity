using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>
    /// Content straight from the project, for loaders in the editor: the Root assets the Play mode profiles discover,
    /// and indexes made in memory for their Indexed types. No content build is needed, and edits show at once, saved or
    /// not. Which profiles count is the user's choice in Preferences.
    /// </summary>
    internal sealed partial class ProjectContentBackend : IContentBackend
    {
        private static readonly ProjectContentBackend s_Instance = new ProjectContentBackend();

        private List<DiscoveryResult> m_Discoveries;

        /// <summary>The profiles to use instead of the user's Play mode choice; for tests.</summary>
        internal static List<ContentProfile> ProfilesOverride { get; set; }

        public event Action Changed;

        public bool IsReady => true;

        public void GetRootAssets<T>(List<T> roots) where T : Object
        {
            var seen = new HashSet<string>();
            foreach (DiscoveryResult discovery in Discoveries())
            {
                foreach (DiscoveredAsset asset in discovery.Assets)
                {
                    if (asset.ContentType.Mode == ContentTypeMode.Root && seen.Add(asset.Path) && typeof(T).IsAssignableFrom(AssetDatabase.GetMainAssetTypeAtPath(asset.Path))
                        && AssetDatabase.LoadMainAssetAtPath(asset.Path) is T root)
                    {
                        roots.Add(root);
                    }
                }
            }
        }

        public void GetIndexes(Type contentType, List<ContentIndex> indexes)
        {
            foreach (ContentProfile profile in Profiles())
            {
                foreach (Type type in profile.ContentTypes.Where(t => t.Mode == ContentTypeMode.Indexed && t.Type != null && contentType.IsAssignableFrom(t.Type)).Select(t => t.Type).Distinct())
                {
                    ContentIndex index = EditorContentIndexes.Get(profile, type);
                    if (index != null)
                    {
                        indexes.Add(index);
                    }
                }
            }
        }

        private static List<ContentProfile> Profiles()
        {
            return ProfilesOverride ?? PlayModeContentSettings.instance.Profiles();
        }

        private List<DiscoveryResult> Discoveries()
        {
            return m_Discoveries ??= Profiles().Select(p => p.Discover()).ToList();
        }

        /// <summary>Forgets what was discovered, so loaders read the project again.</summary>
        internal static void Refresh()
        {
            s_Instance.m_Discoveries = null;
            s_Instance.Changed?.Invoke();
        }

        [OnCodeLoaded]
        private static void OnCodeLoaded()
        {
            ContentBackends.Project = s_Instance;
            EditorApplication.projectChanged += Refresh;
            ObjectChangeEvents.changesPublished += OnChangesPublished;
        }

        [OnCodeUnloading]
        private static void OnCodeUnloading()
        {
            EditorApplication.projectChanged -= Refresh;
            ObjectChangeEvents.changesPublished -= OnChangesPublished;
            if (ContentBackends.Project == s_Instance)
            {
                ContentBackends.Project = null;
            }
        }

        private static void OnChangesPublished(ref ObjectChangeEventStream stream)
        {
            Refresh();
        }
    }
}
