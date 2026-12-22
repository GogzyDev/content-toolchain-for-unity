using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>The Project Settings page for <see cref="ContentToolchainSettings"/>.</summary>
    internal static class ContentToolchainSettingsProvider
    {
        public const string PATH = "Project/Content Toolchain";

        [SettingsProvider]
        private static SettingsProvider Create()
        {
            return new SettingsProvider(PATH, SettingsScope.Project)
            {
                label = "Content Toolchain",
                keywords = new HashSet<string> { "content", "content directory", "profile", "profile folder", "startup", "scan folder", "compatibility", "strict", "lenient", "streaming assets", "dlc", "mods" },
                activateHandler = (_, root) => Build(root),
            };
        }

        private static void Build(VisualElement root)
        {
            ContentToolchainSettings settings = ContentToolchainSettings.instance;
            PackageStyles.Add(root, "Common");
            root.AddToClassList("ct-settings");
            root.Add(new Label("Content Toolchain").WithClass("ct-settings__title"));
            root.Add(new Label("Settings for every content profile and player in this project.").WithClass("ct-settings__note"));

            root.Add(new Label("Content Profiles").WithClass("ct-settings__header"));
            var folderRow = new VisualElement().WithClass("ct-settings__row");
            var folderField = new TextField("New Profile Folder")
            {
                value = settings.ProfileFolder,
                isDelayed = true,
                tooltip = "The folder new content profiles are created in. It's created with the first profile.",
            }.WithClass("ct-settings__grow");
            folderRow.Add(folderField);
            var browse = new Button(() =>
            {
                string chosen = FolderDialog.Choose(settings.ProfileFolder);
                if (chosen != null)
                {
                    folderField.value = chosen;
                }
            }) { tooltip = "Choose a folder." }.WithClass("ct-icon-button");
            browse.iconImage = Background.FromTexture2D((UnityEngine.Texture2D)EditorGUIUtility.IconContent("Folder Icon").image);
            folderRow.Add(browse);
            root.Add(folderRow);

            var problem = new HelpBox(string.Empty, HelpBoxMessageType.Error).WithClass("ct-hidden");
            root.Add(problem);
            folderField.RegisterValueChangedCallback(change =>
            {
                string error = ContentToolchainSettings.ValidateProfileFolder(change.newValue);
                problem.text = error ?? string.Empty;
                problem.EnableInClassList("ct-hidden", error == null);
                if (error == null)
                {
                    settings.ProfileFolder = change.newValue;
                    folderField.SetValueWithoutNotify(settings.ProfileFolder);
                }
            });

            root.Add(new Label("Players").WithClass("ct-settings__header"));
            root.Add(new Label("How players find and check content when they start. A build profile can override Content Compatibility and Scan Folders in its Content section.").WithClass("ct-settings__note"));
            var streamingField = new TextField("StreamingAssets Folder")
            {
                value = settings.StreamingAssetsFolder,
                isDelayed = true,
                tooltip = "The folder under StreamingAssets holding the content directories a player ships. Every content directory in it when the player is built is registered at startup.",
            };
            streamingField.RegisterValueChangedCallback(change =>
            {
                settings.StreamingAssetsFolder = change.newValue;
                streamingField.SetValueWithoutNotify(settings.StreamingAssetsFolder);
            });
            root.Add(streamingField);

            var startupField = new EnumField("Startup Mode", settings.StartupMode)
            {
                tooltip = "Automatic: shipped directories and scan folders register before the first scene's Awake. Manual: when the game calls ContentDirectories.StartAsync(), for example after a splash or consent screen.",
            };
            startupField.RegisterValueChangedCallback(change => settings.StartupMode = (ContentStartupMode)change.newValue);
            root.Add(startupField);

            var compatibilityField = new EnumField("Content Compatibility", settings.Compatibility)
            {
                tooltip = "Strict: refuse any content directory that may not load correctly. Lenient: register directories built with another Unity version, or without type trees from scripts whose fields changed, with a warning; useful during development. Directories built for another platform are refused either way.",
            };
            compatibilityField.RegisterValueChangedCallback(change => settings.Compatibility = (ContentCompatibilityMode)change.newValue);
            root.Add(compatibilityField);

            var scanList = new ScanFolderList(settings.ScanFolders, settings.SetScanFolders, header: false);
            root.Add(new LabeledElement("Scan Folders", scanList, aligned: false) { tooltip = scanList.tooltip });
        }
    }
}
