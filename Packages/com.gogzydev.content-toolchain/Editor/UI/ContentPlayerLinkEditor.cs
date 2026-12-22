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
                root.Add(new LinkModeField(profile.name, link.ModeOf(profile), mode => link.SetMode(profile, mode)));
            }

            root.Add(new Label("Runtime").WithClass("ct-settings__header"));
            var compatibility = new EnumField("Content Compatibility", link.Compatibility) { tooltip = "This player's Content Compatibility, instead of the project's (Project Settings > Content Toolchain)." };
            compatibility.AddToClassList(BaseField<System.Enum>.alignedFieldUssClassName);
            compatibility.SetEnabled(link.OverrideCompatibility);
            compatibility.RegisterValueChangedCallback(change => link.SetCompatibility((ContentCompatibilityMode)change.newValue));
            var overrideCompatibility = new Toggle("Override Content Compatibility") { value = link.OverrideCompatibility };
            overrideCompatibility.AddToClassList(BaseField<bool>.alignedFieldUssClassName);
            overrideCompatibility.RegisterValueChangedCallback(change =>
            {
                link.SetCompatibility(change.newValue ? (ContentCompatibilityMode)compatibility.value : null);
                compatibility.SetEnabled(change.newValue);
            });
            root.Add(overrideCompatibility);
            root.Add(compatibility);

            var scanFolders = new ScanFolderList(link.OverrideScanFolders ? link.ScanFolders : ContentToolchainSettings.instance.ScanFolders, folders => link.SetScanFolders(folders));
            scanFolders.SetEnabled(link.OverrideScanFolders);
            var overrideScan = new Toggle("Override Scan Folders") { value = link.OverrideScanFolders };
            overrideScan.AddToClassList(BaseField<bool>.alignedFieldUssClassName);
            overrideScan.RegisterValueChangedCallback(change =>
            {
                IEnumerable<string> folders = link.ScanFolders.Count > 0 ? link.ScanFolders : ContentToolchainSettings.instance.ScanFolders;
                link.SetScanFolders(change.newValue ? folders : null);
                scanFolders.SetEnabled(change.newValue);
            });
            root.Add(overrideScan);
            root.Add(scanFolders);

            var build = new Button(() => ContentBuildActions.BuildContentFor(buildProfile)) { text = "Build Content", tooltip = "Builds the content this profile links with a Build mode, without a player. Switches to this profile first when it isn't active." };
            root.Add(build);
            return root;
        }
    }
}
