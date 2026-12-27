using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;
using UnityEngine.UIElements;

namespace ContentToolchain.Samples.GettingStarted
{
    /// <summary>
    /// Creates a build profile for the sample, for a platform you choose, so you can make a player without touching
    /// your own build profiles. Its scene list holds only the boot scene: the zone scenes ship in content directories
    /// and load by id. It links the content with <see cref="ContentPlayerLink"/>, as you would in the build profile's
    /// Content section. The sample can't ship one ready-made, because a build profile belongs to one platform.
    /// </summary>
    internal sealed class GettingStartedBuildProfile : EditorWindow
    {
        private const string k_Menu = "Window/Content Toolchain/Samples/Getting Started Build Profile";

        private List<InstalledPlatformInfo> m_Platforms;

        [MenuItem(k_Menu)]
        private static void Open()
        {
            var window = GetWindow<GettingStartedBuildProfile>(true, "Getting Started Build Profile");
            window.minSize = window.maxSize = new Vector2(460, 230);
        }

        private void CreateGUI()
        {
            m_Platforms = BuildProfile.GetInstalledPlatformModules().ToList();
            rootVisualElement.style.paddingLeft = rootVisualElement.style.paddingRight = 12;
            rootVisualElement.style.paddingTop = rootVisualElement.style.paddingBottom = 10;
            rootVisualElement.Add(new Label(
                "Creates a build profile for Lanternfall where Unity keeps build profiles. Its only scene is the boot scene; "
                + "it builds and ships Lanternfall, builds the Sunken Shrine without shipping it, and finds DLC in {GameFolder}/DLC.")
            { style = { whiteSpace = WhiteSpace.Normal, marginBottom = 10 } });

            if (m_Platforms.Count == 0)
            {
                rootVisualElement.Add(new HelpBox("No platform build support is installed. Add one in the Unity Hub.", HelpBoxMessageType.Warning));
                return;
            }

            var platform = new DropdownField("Platform", m_Platforms.Select(p => p.displayName).ToList(), ActivePlatformIndex());
            rootVisualElement.Add(platform);
            rootVisualElement.Add(new Button(() => Create(m_Platforms[platform.index])) { text = "Create", style = { marginTop = 12, alignSelf = Align.FlexEnd } });
        }

        // A guess, for the default only: the public API has no way to map the active build target to a platform.
        private int ActivePlatformIndex()
        {
            string target = EditorUserBuildSettings.activeBuildTarget.ToString();
            int index = m_Platforms.FindIndex(p => target.Contains(p.displayName.TrimEnd('™')) || (target == "StandaloneOSX" && p.displayName == "macOS"));
            return Mathf.Max(0, index);
        }

        private void Create(InstalledPlatformInfo platform)
        {
            string sample = SampleFolder();

            // Unity picks the folder (Assets/Settings/Build Profiles) and makes the name unique.
            BuildProfile profile = BuildProfile.CreateBuildProfile(platform.platformGuid, $"Lanternfall {platform.displayName.TrimEnd('™')}", null);
            if (profile == null)
            {
                Debug.LogError($"Couldn't create a {platform.displayName} build profile. Create one in File > Build Profiles instead.");
                return;
            }

            profile.overrideGlobalScenes = true;
            profile.scenes = new[] { new EditorBuildSettingsScene($"{sample}/Scenes/Lanternfall.unity", true) };
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);

            // The same settings as the build profile's Content section. The sample's own profiles, by path, in case
            // the project has others with the same names.
            ContentPlayerLink link = ContentPlayerLink.GetOrAdd(profile);
            link.SetMode(AssetDatabase.LoadAssetAtPath<ContentProfile>($"{sample}/Profiles/Lanternfall.asset"), ContentBuildMode.BuildAndInclude);
            link.SetMode(AssetDatabase.LoadAssetAtPath<ContentProfile>($"{sample}/Profiles/Sunken Shrine.asset"), ContentBuildMode.Build);
            link.SetScanFolders(new[] { "{GameFolder}/DLC" });

            Selection.activeObject = profile;
            EditorGUIUtility.PingObject(profile);
            Debug.Log($"Created the build profile {AssetDatabase.GetAssetPath(profile)}. Switch to it in File > Build Profiles and build the player.", profile);
            Close();
        }

        // The sample can be imported anywhere under Assets; find it from this script.
        private string SampleFolder()
        {
            string script = AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this));
            return Path.GetDirectoryName(Path.GetDirectoryName(script)).Replace('\\', '/');
        }
    }
}
