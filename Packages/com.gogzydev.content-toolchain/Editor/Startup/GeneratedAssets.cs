using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>
    /// The folder where builds save the assets they generate (content indexes, the player's runtime settings) for the
    /// length of a build. Unity builds only imported assets, so they must be assets for a moment; they're created and
    /// deleted in one batch each, so project postprocessors see one change each way. The folder is left out of
    /// discovery, and removed when code loads if a crash left it behind.
    /// </summary>
    internal static partial class GeneratedAssets
    {
        public const string FOLDER = "Assets/ContentToolchainGenerated";

        /// <summary>True for paths inside the generated folder.</summary>
        public static bool Contains(string path)
        {
            return path != null && (path == FOLDER || path.StartsWith(FOLDER + "/", StringComparison.Ordinal));
        }

        /// <summary>Saves the assets under their names in one batch, and returns their paths in the same order.</summary>
        public static List<string> Save(IReadOnlyList<UnityEngine.Object> assets)
        {
            var paths = new List<string>(assets.Count);
            if (assets.Count == 0)
            {
                return paths;
            }

            if (!AssetDatabase.IsValidFolder(FOLDER))
            {
                AssetDatabase.CreateFolder("Assets", Path.GetFileName(FOLDER));
            }

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (UnityEngine.Object asset in assets)
                {
                    string path = AssetDatabase.GenerateUniqueAssetPath($"{FOLDER}/{asset.name}.asset");
                    AssetDatabase.CreateAsset(asset, path);
                    paths.Add(path);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.SaveAssets();
            return paths;
        }

        /// <summary>Deletes the folder and everything in it, if it exists.</summary>
        public static void Delete()
        {
            if (AssetDatabase.IsValidFolder(FOLDER))
            {
                AssetDatabase.DeleteAsset(FOLDER);
            }
        }

        [OnCodeLoaded]
        private static void OnCodeLoaded()
        {
            EditorApplication.delayCall += DeleteLeftovers;
        }

        [OnCodeUnloading]
        private static void OnCodeUnloading()
        {
            EditorApplication.delayCall -= DeleteLeftovers;
        }

        private static void DeleteLeftovers()
        {
            if (AssetDatabase.IsValidFolder(FOLDER) && !BuildPipeline.isBuildingPlayer)
            {
                Debug.Log($"Content Toolchain: deleted {FOLDER}, left behind by a build that didn't finish.");
                Delete();

                // A player build that didn't finish may have left its generated settings among the preloaded assets.
                Object[] preloaded = PlayerSettings.GetPreloadedAssets();
                if (preloaded.Any(a => a == null || a is ContentRuntimeSettings))
                {
                    PlayerSettings.SetPreloadedAssets(preloaded.Where(a => a != null && !(a is ContentRuntimeSettings)).ToArray());
                    AssetDatabase.SaveAssets();
                }
            }
        }
    }
}
