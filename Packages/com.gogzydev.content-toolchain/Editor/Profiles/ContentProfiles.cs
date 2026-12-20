using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>Finds and creates content profile assets.</summary>
    internal static class ContentProfiles
    {
        /// <summary>Every content profile in the project, sorted by asset path.</summary>
        public static List<ContentProfile> FindAll()
        {
            var paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(ContentProfile)))
            {
                paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            }

            paths.Sort(StringComparer.Ordinal);
            var profiles = new List<ContentProfile>(paths.Count);
            foreach (string path in paths)
            {
                if (AssetDatabase.LoadMainAssetAtPath(path) is ContentProfile profile)
                {
                    profiles.Add(profile);
                }
            }

            return profiles;
        }

        /// <summary>Creates a profile with a unique name in the folder set in the project settings, creating the folder if needed.</summary>
        public static ContentProfile Create(string name = "New Content Profile")
        {
            string folder = ContentToolchainSettings.instance.ProfileFolder;
            string error = ContentToolchainSettings.ValidateProfileFolder(folder);
            if (error != null)
            {
                Debug.LogWarning($"Content profile folder: {error} Using {ContentToolchainSettings.DEFAULT_PROFILE_FOLDER} instead; fix it in Project Settings > Content Toolchain.");
                folder = ContentToolchainSettings.DEFAULT_PROFILE_FOLDER;
            }

            EnsureFolder(folder);
            var profile = ScriptableObject.CreateInstance<ContentProfile>();
            AssetDatabase.CreateAsset(profile, AssetDatabase.GenerateUniqueAssetPath($"{folder}/{name}.asset"));
            return profile;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            int slash = folder.LastIndexOf('/');
            string parent = folder.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder.Substring(slash + 1));
        }
    }
}
