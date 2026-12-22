using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Finds the project's content profiles, for scripts, the command line and the Unity CLI commands, which all name
    /// profiles the same way: by asset name, or by build name when no asset has that name.
    /// </summary>
    public static class ContentProfiles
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

        /// <summary>
        /// The profile with this asset name, or else this build name, ignoring case; null when there's none. Throws when
        /// the name matches more than one profile: use the asset name then, which the exception lists.
        /// </summary>
        public static ContentProfile Find(string name)
        {
            if (TryResolve(name, FindAll(), out ContentProfile profile, out string problem))
            {
                return profile;
            }

            return profile == null && problem.StartsWith("Content Toolchain: no content profile", StringComparison.Ordinal) ? null : throw new ArgumentException(problem, nameof(name));
        }

        /// <summary>Resolves a name as <see cref="Find"/> does, with a message saying what's wrong and how to fix it.</summary>
        internal static bool TryResolve(string name, IReadOnlyList<ContentProfile> all, out ContentProfile profile, out string problem)
        {
            profile = null;
            problem = null;
            List<ContentProfile> matches = all.Where(p => string.Equals(p.name, name, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0)
            {
                matches = all.Where(p => string.Equals(p.BuildName, name, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (matches.Count == 1)
            {
                profile = matches[0];
                return true;
            }

            string known = all.Count == 0 ? "The project has no content profiles." : $"Profiles: {string.Join(", ", all.Select(p => p.name))}.";
            problem = matches.Count == 0
                ? $"Content Toolchain: no content profile is named '{name}'. {known}"
                : $"Content Toolchain: '{name}' names {matches.Count} content profiles; use their asset names: {string.Join(", ", matches.Select(p => AssetDatabase.GetAssetPath(p)))}.";
            return false;
        }

        /// <summary>Creates a profile with a unique name in the folder set in the project settings, creating the folder if needed.</summary>
        internal static ContentProfile Create(string name = "New Content Profile")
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
