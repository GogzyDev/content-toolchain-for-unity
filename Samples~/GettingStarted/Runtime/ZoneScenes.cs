using Unity.Loading;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContentToolchain.Samples.GettingStarted
{
    /// <summary>
    /// Loads a zone's scene by its <see cref="LoadableSceneId"/>. In a player, and in Play mode with built content, the
    /// scene comes from the registered content directory that holds it. In Play mode with project content nothing is
    /// built, and Unity loads a scene that isn't in the build list only through <c>EditorSceneManager</c>.
    /// </summary>
    public static class ZoneScenes
    {
        /// <summary>Loads <paramref name="scene"/> next to the scenes already open, and returns it.</summary>
        public static async Awaitable<Scene> LoadAsync(LoadableSceneId scene)
        {
            Scene loaded = default;
            void OnLoaded(Scene candidate, LoadSceneMode mode) => loaded = loaded.IsValid() ? loaded : candidate;

            var parameters = new LoadSceneParameters(LoadSceneMode.Additive);
            SceneManager.sceneLoaded += OnLoaded;
            try
            {
                await Begin(scene, parameters);
            }
            finally
            {
                SceneManager.sceneLoaded -= OnLoaded;
            }

            return loaded;
        }

        private static AsyncOperation Begin(LoadableSceneId scene, LoadSceneParameters parameters)
        {
#if UNITY_EDITOR
            if (ContentDirectories.UsesProjectContent)
            {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(UnityEditor.LoadableSceneIdEditorUtility.LoadableSceneIdToGuid(scene));
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, parameters);
            }
#endif
            return SceneManager.LoadSceneAsync(scene, parameters);
        }
    }
}
