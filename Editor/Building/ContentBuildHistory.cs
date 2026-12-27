using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// What each profile's last build contained, per build target, kept in <c>Library/</c>. Builds compare against it to
    /// find assets that ship in two content directories, even when the other directory was built earlier.
    /// </summary>
    internal static class ContentBuildHistory
    {
        internal static string Folder { get; set; } = "Library/ContentToolchain/BuildHistory";

        /// <summary>One profile's last build for one target.</summary>
        [Serializable]
        internal sealed class Entry
        {
            public string ProfileGuid;
            public string BuildName;
            public string BuildTarget;
            public string OutputFolder;
            public List<string> Assets = new List<string>();

            /// <summary>The <c>[SerializeReference]</c> types the directory's data uses, as "assembly|namespace|class", for stripping safety.</summary>
            public List<string> ManagedReferenceTypes = new List<string>();
        }

        public static void Save(Entry entry)
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(PathOf(entry.ProfileGuid, entry.BuildTarget), JsonUtility.ToJson(entry, true));
        }

        /// <summary>The last build of every profile for <paramref name="target"/> whose profile still exists.</summary>
        public static List<Entry> LoadAll(BuildTarget target)
        {
            var entries = new List<Entry>();
            if (!Directory.Exists(Folder))
            {
                return entries;
            }

            foreach (string file in Directory.GetFiles(Folder, $"*-{target}.json"))
            {
                Entry entry = Read(file);
                if (entry != null && entry.BuildTarget == target.ToString() && !string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(entry.ProfileGuid)))
                {
                    entries.Add(entry);
                }
            }

            return entries.OrderBy(e => e.BuildName, StringComparer.Ordinal).ToList();
        }

        public static Entry Load(string profileGuid, BuildTarget target)
        {
            string file = PathOf(profileGuid, target.ToString());
            return File.Exists(file) ? Read(file) : null;
        }

        private static Entry Read(string file)
        {
            try
            {
                return JsonUtility.FromJson<Entry>(File.ReadAllText(file));
            }
            catch (Exception exception) when (exception is ArgumentException || exception is IOException)
            {
                return null;
            }
        }

        private static string PathOf(string profileGuid, string target)
        {
            return Path.Combine(Folder, $"{profileGuid}-{target}.json");
        }
    }
}
