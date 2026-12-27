using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Toolbars;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// A dropdown beside the Play buttons that shows where Play mode takes content from and switches it in one click,
    /// with the profiles and scan folders, instead of opening Preferences. Disabled in Play mode, since the source applies
    /// when Play mode starts.
    /// </summary>
    internal static partial class PlayModeContentToolbar
    {
        public const string PATH = "Content Toolchain/Play Mode Content";

        [MainToolbarElement(PATH, defaultDockPosition = MainToolbarDockPosition.Middle)]
        private static MainToolbarElement Create()
        {
            PlayModeContentSettings settings = PlayModeContentSettings.instance;
            bool built = settings.Source == PlayModeContentSource.BuiltContent;
            var icon = AssetPreview.GetMiniTypeThumbnail(typeof(ContentProfile)) as Texture2D;
            string tooltip = built
                ? "Play mode loads each chosen profile's last content build, as a player does. Click to change."
                : "Play mode loads content straight from the project. Click to change.";
            var content = new MainToolbarContent(built ? "Content: Built" : "Content: Project", icon, tooltip);
            return new MainToolbarDropdown(content, ShowMenu) { enabled = !EditorApplication.isPlayingOrWillChangePlaymode };
        }

        /// <summary>Redraws the dropdown after the settings changed.</summary>
        public static void Refresh()
        {
            MainToolbar.Refresh(PATH);
        }

        [OnCodeLoaded]
        private static void OnCodeLoaded()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [OnCodeUnloading]
        private static void OnCodeUnloading()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            Refresh();
        }

        private static void ShowMenu(Rect rect)
        {
            PlayModeContentSettings settings = PlayModeContentSettings.instance;
            bool built = settings.Source == PlayModeContentSource.BuiltContent;
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Project"), !built, () => settings.Source = PlayModeContentSource.Project);
            menu.AddItem(new GUIContent("Built Content"), built, () => settings.Source = PlayModeContentSource.BuiltContent);
            menu.AddSeparator(string.Empty);

            menu.AddItem(new GUIContent("Profiles/All Profiles"), settings.UseAllProfiles, () => settings.UseAllProfiles = !settings.UseAllProfiles);
            menu.AddSeparator("Profiles/");
            List<ContentProfile> profiles = ContentProfiles.FindAll();
            foreach (ContentProfile profile in profiles)
            {
                bool chosen = settings.UseAllProfiles || settings.IsChosen(profile);
                menu.AddItem(new GUIContent("Profiles/" + profile.name), chosen, () =>
                {
                    // Choosing one profile from "all" keeps the others chosen, minus this one.
                    if (settings.UseAllProfiles)
                    {
                        foreach (ContentProfile other in profiles)
                        {
                            settings.SetChosen(other, other != profile);
                        }

                        settings.UseAllProfiles = false;
                        return;
                    }

                    settings.SetChosen(profile, !chosen);
                });
            }

            if (built)
            {
                menu.AddItem(new GUIContent("Scan Folders"), settings.ScanFolders, () => settings.ScanFolders = !settings.ScanFolders);
            }
            else
            {
                menu.AddDisabledItem(new GUIContent("Scan Folders"), false);
            }

            List<ContentProfile> missing = built ? PlayModeStartup.MissingBuilds(settings.Profiles()) : new List<ContentProfile>();
            if (missing.Count > 0)
            {
                menu.AddSeparator(string.Empty);
                menu.AddItem(new GUIContent($"Build Missing Content ({missing.Count})"), false, () => EditorApplication.delayCall += PlayModeContentSettingsProvider.BuildMissing);
            }

            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent("Preferences..."), false, () => SettingsService.OpenUserPreferences(PlayModeContentSettingsProvider.PATH));
            menu.DropDown(rect);
        }
    }
}
