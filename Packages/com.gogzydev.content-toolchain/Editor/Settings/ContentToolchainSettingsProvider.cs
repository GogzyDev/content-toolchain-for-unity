using System.Collections.Generic;
using UnityEditor;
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
                keywords = new HashSet<string> { "content", "content directory", "profile", "profile folder" },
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
        }
    }
}
