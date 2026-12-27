using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>Where Play mode takes content from.</summary>
    internal enum PlayModeContentSource
    {
        /// <summary>Straight from the project: no build needed, unsaved edits show.</summary>
        Project = 0,

        /// <summary>From each chosen profile's last content build for the editor's platform, registered as in a player.</summary>
        BuiltContent = 1,
    }

    /// <summary>
    /// How Play mode uses content, for the current user in this project: from the project or from built content, which
    /// profiles, and whether scan folders count. Each developer chooses their own, like Addressables' Play mode script,
    /// so it's saved in UserSettings, not shared through version control. Edited in Preferences &gt; Content Toolchain.
    /// </summary>
    [FilePath("UserSettings/ContentToolchain/PlayModeContent.asset", FilePathAttribute.Location.ProjectFolder)]
    internal sealed class PlayModeContentSettings : ScriptableSingleton<PlayModeContentSettings>
    {
        [SerializeField] private PlayModeContentSource m_Source = PlayModeContentSource.Project;
        [SerializeField] private bool m_UseAllProfiles = true;
        [SerializeField] private List<ContentProfile> m_Profiles = new List<ContentProfile>();
        [SerializeField] private bool m_ScanFolders;

        public PlayModeContentSource Source
        {
            get => m_Source;
            set
            {
                m_Source = value;
                Changed();
            }
        }

        /// <summary>When true, Play mode uses every content profile in the project.</summary>
        public bool UseAllProfiles
        {
            get => m_UseAllProfiles;
            set
            {
                m_UseAllProfiles = value;
                Changed();
            }
        }

        /// <summary>Built content only: register the project's scan folders too, with {GameFolder} as the project folder.</summary>
        public bool ScanFolders
        {
            get => m_ScanFolders;
            set
            {
                m_ScanFolders = value;
                Changed();
            }
        }

        public bool IsChosen(ContentProfile profile)
        {
            return m_Profiles.Contains(profile);
        }

        public void SetChosen(ContentProfile profile, bool chosen)
        {
            m_Profiles.RemoveAll(p => p == null || p == profile);
            if (chosen)
            {
                m_Profiles.Add(profile);
            }

            Changed();
        }

        // Saved at once, and shown in the main toolbar's switch, which may not be the view that changed it.
        private void Changed()
        {
            Save(true);
            PlayModeContentToolbar.Refresh();
        }

        /// <summary>The profiles Play mode uses, in the order they're found.</summary>
        public List<ContentProfile> Profiles()
        {
            List<ContentProfile> all = ContentProfiles.FindAll();
            return m_UseAllProfiles ? all : all.Where(IsChosen).ToList();
        }
    }
}
