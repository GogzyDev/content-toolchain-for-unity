using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>The Preferences page for <see cref="PlayModeContentSettings"/>.</summary>
    internal static class PlayModeContentSettingsProvider
    {
        public const string PATH = "Preferences/Content Toolchain";

        [SettingsProvider]
        private static SettingsProvider Create()
        {
            return new SettingsProvider(PATH, SettingsScope.User)
            {
                label = "Content Toolchain",
                keywords = new HashSet<string> { "content", "play mode", "profile", "built content", "content directory" },
                activateHandler = (_, root) => Build(root),
            };
        }

        private static void Build(VisualElement root)
        {
            PlayModeContentSettings settings = PlayModeContentSettings.instance;
            PackageStyles.Add(root, "Common");
            root.AddToClassList("ct-settings");
            root.Add(new Label("Content Toolchain").WithClass("ct-settings__title"));
            root.Add(new Label("How Play mode uses content. These settings are yours and apply to this project only.").WithClass("ct-settings__note"));

            var source = new EnumField("Play Mode Content", settings.Source)
            {
                tooltip = "Project: assets straight from the project, no build needed. Built Content: each chosen profile's last content build for the editor's platform, registered as in a player, to test real builds.",
            };
            source.AddToClassList(BaseField<System.Enum>.alignedFieldUssClassName);
            root.Add(source);

            var scan = new Toggle("Scan Folders")
            {
                value = settings.ScanFolders,
                tooltip = "Also register the content directories in the project's scan folders, with {GameFolder} meaning the project folder. Built Content only.",
            };
            scan.AddToClassList(BaseField<bool>.alignedFieldUssClassName);
            scan.RegisterValueChangedCallback(change => settings.ScanFolders = change.newValue);
            root.Add(scan);

            var list = new VisualElement().WithClass("ct-settings__profiles");
            var missing = new HelpBox(string.Empty, HelpBoxMessageType.Warning).WithClass("ct-hidden");
            var build = new Button { text = "Build Missing Content" }.WithClass("ct-hidden");
            build.clicked += () => EditorApplication.delayCall += () =>
            {
                // Content builds for the active target only, with the scripts compiled for it.
                if (EditorUserBuildSettings.activeBuildTarget != PlayModeStartup.EditorTarget)
                {
                    EditorUtility.DisplayDialog("Build Missing Content", $"Play mode loads content built for {PlayModeStartup.EditorTarget}, and the active platform is {EditorUserBuildSettings.activeBuildTarget}. Switch to a {PlayModeStartup.EditorTarget} build profile in File > Build Profiles, then build again.", "OK");
                    return;
                }

                ContentBuilder.Build(PlayModeStartup.MissingBuilds(settings.Profiles()));
                Refresh();
            };

            var useAll = new Toggle("Use All Profiles") { value = settings.UseAllProfiles };
            useAll.AddToClassList(BaseField<bool>.alignedFieldUssClassName);
            root.Add(useAll);
            root.Add(list);
            root.Add(missing);
            root.Add(build);

            List<ContentProfile> profiles = ContentProfiles.FindAll();
            if (profiles.Count == 0)
            {
                list.Add(new Label("The project has no content profiles."));
            }

            foreach (ContentProfile profile in profiles)
            {
                var chosen = new Toggle(profile.name) { value = settings.IsChosen(profile) };
                chosen.RegisterValueChangedCallback(change =>
                {
                    settings.SetChosen(profile, change.newValue);
                    Refresh();
                });
                list.Add(chosen);
            }

            void Refresh()
            {
                list.SetEnabled(!settings.UseAllProfiles);
                scan.SetEnabled(settings.Source == PlayModeContentSource.BuiltContent);
                List<ContentProfile> notBuilt = settings.Source == PlayModeContentSource.BuiltContent ? PlayModeStartup.MissingBuilds(settings.Profiles()) : new List<ContentProfile>();
                missing.text = $"Not built for {PlayModeStartup.EditorTarget} yet, so Play mode can't use them: {string.Join(", ", notBuilt.ConvertAll(p => p.name))}.";
                missing.EnableInClassList("ct-hidden", notBuilt.Count == 0);
                build.EnableInClassList("ct-hidden", notBuilt.Count == 0);
            }

            source.RegisterValueChangedCallback(change =>
            {
                settings.Source = (PlayModeContentSource)change.newValue;
                Refresh();
            });
            useAll.RegisterValueChangedCallback(change =>
            {
                settings.UseAllProfiles = change.newValue;
                Refresh();
            });
            Refresh();
        }
    }
}
