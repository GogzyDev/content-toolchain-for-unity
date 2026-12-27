using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// The Content section of a player build profile: which content profiles its builds build and ship, and its runtime
    /// overrides. Shown in the Build Profiles window and the build profile's Inspector.
    /// </summary>
    [CustomEditor(typeof(ContentPlayerLink))]
    internal sealed class ContentPlayerLinkEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var link = (ContentPlayerLink)target;
            var buildProfile = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GetAssetPath(link)) as BuildProfile;
            var root = new VisualElement().WithClass("ct-player-link");
            PackageStyles.Add(root, "Common");

            root.Add(new Label("Content profiles this player builds before itself and ships.").WithClass("ct-settings__note"));
            List<ContentProfile> profiles = ContentProfiles.FindAll();
            if (profiles.Count == 0)
            {
                root.Add(new Label("The project has no content profiles. Create one with Assets > Create > Content Toolchain > Content Profile."));
            }

            foreach (ContentProfile profile in profiles)
            {
                root.Add(new LinkModeField(profile, link.ModeOf(profile), mode => link.SetMode(profile, mode)));
            }

            root.Add(new Label("Runtime").WithClass("ct-settings__header"));
            // Off, a field shows the project's value, which is what the player uses; on, the player's own, which the link keeps
            // while the override is off.
            ContentToolchainSettings project = ContentToolchainSettings.instance;
            var compatibility = new EnumField("Content Compatibility", link.OverrideCompatibility ? link.Compatibility : project.Compatibility) { tooltip = "How strictly this player checks that content directories match it. Off: the project's setting (Project Settings > Content Toolchain)." };
            compatibility.AddToClassList(BaseField<System.Enum>.alignedFieldUssClassName);
            compatibility.RegisterValueChangedCallback(change => link.SetCompatibility((ContentCompatibilityMode)change.newValue));
            root.Add(new OverrideRow(compatibility, link.OverrideCompatibility, on =>
            {
                compatibility.SetValueWithoutNotify(on ? link.Compatibility : project.Compatibility);
                link.SetCompatibility(on ? link.Compatibility : null);
            }));

            // The platform of a build profile is known only while it's active, so only then can the folders be checked here;
            // player builds always check them.
            var scanProblem = new HelpBox(string.Empty, HelpBoxMessageType.Warning).WithClass("ct-issue");
            void CheckScanFolders()
            {
                string problem = BuildProfile.GetActiveBuildProfile() == buildProfile
                    ? ScanFolderCheck.Problem(EditorUserBuildSettings.activeBuildTarget, ContentPlayerLink.ScanFoldersFor(buildProfile))
                    : null;
                scanProblem.text = problem != null ? char.ToUpperInvariant(problem[0]) + problem.Substring(1) : string.Empty;
                scanProblem.style.display = problem != null ? DisplayStyle.Flex : DisplayStyle.None;
            }

            var scanFolders = new ScanFolderList(link.OverrideScanFolders ? link.ScanFolders : project.ScanFolders, folders =>
            {
                link.SetScanFolders(folders);
                CheckScanFolders();
            }, header: false);
            var scanField = new LabeledElement("Scan Folders", scanFolders) { tooltip = scanFolders.tooltip + " Off: the project's folders (Project Settings > Content Toolchain)." };
            root.Add(new OverrideRow(scanField, link.OverrideScanFolders, on =>
            {
                // A player with no folders of its own starts from the project's.
                IReadOnlyList<string> own = link.ScanFolders.Count > 0 ? link.ScanFolders : project.ScanFolders;
                scanFolders.SetFolders(on ? own : project.ScanFolders);
                link.SetScanFolders(on ? own : null);
                CheckScanFolders();
            }));
            root.Add(scanProblem);
            CheckScanFolders();

            var buttons = new VisualElement().WithClass("ct-player-link__buttons");
            buttons.Add(new Button(() => ContentBuildActions.BuildContentFor(buildProfile)) { text = "Build Content", tooltip = "Builds the content this profile links with a Build mode, without a player. Switches to this profile first when it isn't active." });

            // When Unity's Build button can't be extended, it builds players without their content; this one doesn't.
            if (!ContentPlayerBuild.HandlesBuildButton)
            {
                var player = new Button(() => EditorApplication.delayCall += ContentBuildActions.BuildPlayer) { text = "Build Player", tooltip = "Builds this profile's content, then its player. Use it instead of the Build button, which can't build content in this Unity version." };
                player.SetEnabled(BuildProfile.GetActiveBuildProfile() == buildProfile);
                buttons.Add(player);
            }

            root.Add(buttons);
            return root;
        }
    }
}
