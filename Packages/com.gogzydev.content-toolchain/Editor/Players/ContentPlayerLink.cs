using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// The content of one player build profile: which content profiles its builds build and ship, and the runtime
    /// settings it overrides. Stored on the build profile itself (Unity's build profile component API), so the player
    /// and its content are configured in one place, survive renames and moves, and the content profiles stay free of
    /// player concerns. Edited in the Build Profiles window, from the content profile when that section isn't
    /// available, or from scripts with <see cref="GetOrAdd"/> and the <c>Set</c> methods; all edit this same data.
    /// </summary>
    /// <example>
    /// <code>
    /// ContentPlayerLink link = ContentPlayerLink.GetOrAdd(buildProfile);
    /// link.SetMode(ContentProfiles.Find("Base"), ContentBuildMode.BuildAndInclude);
    /// link.SetMode(ContentProfiles.Find("Dlc"), ContentBuildMode.Build);
    /// link.SetScanFolders(new[] { "{GameFolder}/DLC" });
    /// </code>
    /// </example>
    public sealed class ContentPlayerLink : ScriptableObject
    {
        [SerializeField] private List<Entry> m_Profiles = new List<Entry>();
        [SerializeField] private bool m_OverrideScanFolders;
        [SerializeField] private List<string> m_ScanFolders = new List<string>();
        [SerializeField] private bool m_OverrideCompatibility;
        [SerializeField] private ContentCompatibilityMode m_Compatibility = ContentCompatibilityMode.Strict;

        /// <summary>The linked content profiles and what the player's builds do with each; missing profiles skipped.</summary>
        public IReadOnlyList<Entry> Profiles => m_Profiles.Where(e => e.Profile != null).ToList();

        /// <summary>Whether this player uses its own scan folders instead of the project's.</summary>
        public bool OverrideScanFolders => m_OverrideScanFolders;

        /// <summary>The scan folders this player uses when <see cref="OverrideScanFolders"/> is on; kept while it's off.</summary>
        public IReadOnlyList<string> ScanFolders => m_ScanFolders;

        /// <summary>Whether this player uses its own Content Compatibility instead of the project's.</summary>
        public bool OverrideCompatibility => m_OverrideCompatibility;

        /// <summary>The Content Compatibility this player uses when <see cref="OverrideCompatibility"/> is on; kept while it's off.</summary>
        public ContentCompatibilityMode Compatibility => m_Compatibility;

        /// <summary>The profiles the player builds before itself.</summary>
        public IEnumerable<ContentProfile> Built => Profiles.Where(e => e.Builds).Select(e => e.Profile);

        /// <summary>The profiles the player ships.</summary>
        public IEnumerable<ContentProfile> Included => Profiles.Where(e => e.Includes).Select(e => e.Profile);

        /// <summary>The mode of <paramref name="profile"/>, or null when it isn't linked.</summary>
        public ContentBuildMode? ModeOf(ContentProfile profile)
        {
            foreach (Entry entry in m_Profiles)
            {
                if (entry.Profile == profile)
                {
                    return entry.Mode;
                }
            }

            return null;
        }

        /// <summary>
        /// Links <paramref name="profile"/> with <paramref name="mode"/>, or unlinks it when the mode is null. Like every
        /// <c>Set</c> method, it records an undo step and saves the build profile.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="profile"/> is null.</exception>
        public void SetMode(ContentProfile profile, ContentBuildMode? mode)
        {
            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile), "Pass the content profile to link; ContentProfiles.Find looks one up by name.");
            }

            Undo.RecordObject(this, "Change Linked Content");
            int index = m_Profiles.FindIndex(e => e.Profile == profile);
            if (mode == null)
            {
                if (index >= 0)
                {
                    m_Profiles.RemoveAt(index);
                }
            }
            else if (index >= 0)
            {
                m_Profiles[index] = new Entry(profile, mode.Value);
            }
            else
            {
                m_Profiles.Add(new Entry(profile, mode.Value));
            }

            Save();
        }

        /// <summary>Sets the scan folder override; null turns it off and keeps the folders, to turn it on again.</summary>
        public void SetScanFolders(IEnumerable<string> folders)
        {
            Undo.RecordObject(this, "Change Scan Folders");
            m_OverrideScanFolders = folders != null;
            if (folders != null)
            {
                m_ScanFolders = folders.ToList();
            }

            Save();
        }

        /// <summary>Sets the Content Compatibility override; null turns it off and keeps the value, to turn it on again.</summary>
        public void SetCompatibility(ContentCompatibilityMode? compatibility)
        {
            Undo.RecordObject(this, "Change Content Compatibility");
            m_OverrideCompatibility = compatibility != null;
            if (compatibility != null)
            {
                m_Compatibility = compatibility.Value;
            }

            Save();
        }

        /// <summary>The scan folders a player built from this profile uses.</summary>
        public static IReadOnlyList<string> ScanFoldersFor(BuildProfile profile)
        {
            ContentPlayerLink link = Of(profile);
            return link != null && link.OverrideScanFolders ? link.ScanFolders : ContentToolchainSettings.instance.ScanFolders;
        }

        /// <summary>The Content Compatibility a player built from this profile uses.</summary>
        public static ContentCompatibilityMode CompatibilityFor(BuildProfile profile)
        {
            ContentPlayerLink link = Of(profile);
            return link != null && link.OverrideCompatibility ? link.Compatibility : ContentToolchainSettings.instance.Compatibility;
        }

        /// <summary>The link stored on <paramref name="profile"/>, or null.</summary>
        public static ContentPlayerLink Of(BuildProfile profile)
        {
            return profile != null ? profile.GetComponent<ContentPlayerLink>() : null;
        }

        /// <summary>
        /// The link stored on <paramref name="profile"/>, added if it has none. Only build profile assets can hold one;
        /// the classic platform profiles have no asset to store it in.
        /// </summary>
        /// <exception cref="ArgumentException"><paramref name="profile"/> is null or not an asset.</exception>
        public static ContentPlayerLink GetOrAdd(BuildProfile profile)
        {
            if (profile == null || !AssetDatabase.Contains(profile))
            {
                throw new ArgumentException("Only build profile assets can link content; create a build profile in File > Build Profiles.", nameof(profile));
            }

            ContentPlayerLink link = Of(profile);
            if (link == null)
            {
                link = profile.CreateComponent<ContentPlayerLink>();
                AssetDatabase.SaveAssetIfDirty(profile);
            }

            return link;
        }

        /// <summary>Every build profile asset in the project with its link, if it has one.</summary>
        internal static List<(BuildProfile Profile, ContentPlayerLink Link)> FindAll()
        {
            var all = new List<(BuildProfile, ContentPlayerLink)>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(BuildProfile)))
            {
                var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(AssetDatabase.GUIDToAssetPath(guid));
                if (profile != null)
                {
                    all.Add((profile, Of(profile)));
                }
            }

            return all.OrderBy(p => p.Item1.name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>The build profiles that link <paramref name="content"/>, with its mode in each.</summary>
        internal static List<(BuildProfile Profile, ContentBuildMode Mode)> PlayersOf(ContentProfile content)
        {
            var players = new List<(BuildProfile, ContentBuildMode)>();
            foreach ((BuildProfile profile, ContentPlayerLink link) in FindAll())
            {
                ContentBuildMode? mode = link != null ? link.ModeOf(content) : null;
                if (mode != null)
                {
                    players.Add((profile, mode.Value));
                }
            }

            return players;
        }

        private void Save()
        {
            EditorUtility.SetDirty(this);
            AssetDatabase.SaveAssetIfDirty(this);
        }

        /// <summary>One linked content profile and what the player's builds do with it.</summary>
        [Serializable]
        public struct Entry
        {
            [SerializeField] private ContentProfile m_Profile;
            [SerializeField] private ContentBuildMode m_Mode;

            internal Entry(ContentProfile profile, ContentBuildMode mode)
            {
                m_Profile = profile;
                m_Mode = mode;
            }

            /// <summary>The content profile.</summary>
            public ContentProfile Profile => m_Profile;

            /// <summary>Whether the player build builds its content, ships its last build, or both.</summary>
            public ContentBuildMode Mode => m_Mode;

            /// <summary>True when the player builds this content first.</summary>
            public bool Builds => m_Mode != ContentBuildMode.Include;

            /// <summary>True when the player ships this content.</summary>
            public bool Includes => m_Mode != ContentBuildMode.Build;
        }
    }
}
