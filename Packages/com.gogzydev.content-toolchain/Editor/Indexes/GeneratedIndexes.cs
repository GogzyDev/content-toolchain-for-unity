using System;
using System.Collections.Generic;
using System.IO;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// The folder where builds save content indexes for the length of a build. Unity builds only imported assets, so the
    /// indexes must be assets for a moment; they're created and deleted in one batch each, so project postprocessors see
    /// one change each way. The folder is left out of discovery, and removed when code loads if a crash left it behind.
    /// </summary>
    internal static partial class GeneratedIndexes
    {
        public const string FOLDER = "Assets/ContentToolchainGenerated";

        /// <summary>True for paths inside the generated folder.</summary>
        public static bool Contains(string path)
        {
            return path != null && (path == FOLDER || path.StartsWith(FOLDER + "/", StringComparison.Ordinal));
        }

        /// <summary>Saves the indexes as assets, named after their build name and type, and returns their paths in the same order.</summary>
        public static List<string> Save(IReadOnlyList<(string BuildName, ContentIndex Index)> indexes)
        {
            var paths = new List<string>(indexes.Count);
            if (indexes.Count == 0)
            {
                return paths;
            }

            Delete();
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(FOLDER));
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach ((string buildName, ContentIndex index) in indexes)
                {
                    string path = AssetDatabase.GenerateUniqueAssetPath($"{FOLDER}/{buildName} {index.name}.asset");
                    AssetDatabase.CreateAsset(index, path);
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
                Debug.Log($"Content Toolchain: deleted {FOLDER}, left behind by a content build that didn't finish.");
                Delete();
            }
        }
    }
}
