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

            var folderField = new TextField("New Profile Folder")
            {
                value = settings.ProfileFolder,
                isDelayed = true,
                tooltip = "The folder new content profiles are created in. It's created with the first profile.",
            };
            folderField.AddToClassList(BaseField<string>.alignedFieldUssClassName);
            root.Add(folderField);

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

            root.Add(new Label("Runtime").WithClass("ct-settings__header"));
            var streamingField = new TextField("StreamingAssets Folder")
            {
                value = settings.StreamingAssetsFolder,
                isDelayed = true,
                tooltip = "The folder under StreamingAssets holding the content directories a player ships. Every content directory in it when the player is built is registered at startup.",
            };
            streamingField.AddToClassList(BaseField<string>.alignedFieldUssClassName);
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
            startupField.AddToClassList(BaseField<System.Enum>.alignedFieldUssClassName);
            startupField.RegisterValueChangedCallback(change => settings.StartupMode = (ContentStartupMode)change.newValue);
            root.Add(startupField);

            var compatibilityField = new EnumField("Content Compatibility", settings.Compatibility)
            {
                tooltip = "Strict: refuse any content directory that may not load correctly. Lenient: register directories built with another Unity version, or without type trees from scripts whose fields changed, with a warning; useful during development. Directories built for another platform are refused either way.",
            };
            compatibilityField.AddToClassList(BaseField<System.Enum>.alignedFieldUssClassName);
            compatibilityField.RegisterValueChangedCallback(change => settings.Compatibility = (ContentCompatibilityMode)change.newValue);
            root.Add(compatibilityField);

            var scanList = new ScanFolderList(settings.ScanFolders, settings.SetScanFolders);
            root.Add(scanList);
        }
    }
}
