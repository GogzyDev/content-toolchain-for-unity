using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace ContentToolchain.PlatformCheck
{
    /// <summary>
    /// Builds the platform check player (see PlatformCheck) for the active build target, once per scripting backend,
    /// with the fixtures' content: Base shipped, Dlc copied next to the player into its <c>DLC</c> scan folder. It
    /// uses the active build profile, "Platform Check &lt;platform&gt;". A platform without a committed one (macOS, Windows:
    /// their modules aren't installed where the project is developed) gets it from <see cref="CreateProfile"/> in a first
    /// Unity run, since a profile only becomes active in the next one. Development project only.
    /// </summary>
    /// <example>
    /// <c>Unity -batchmode -quit -projectPath . -buildTarget Win64 -executeMethod
    /// ContentToolchain.PlatformCheck.PlatformCheckBuild.CreateProfile</c>, then <c>Unity -batchmode -quit -projectPath .
    /// -activeBuildProfile "Assets/Settings/Build Profiles/Platform Check Windows.asset" -executeMethod
    /// ContentToolchain.PlatformCheck.PlatformCheckBuild.Build -platformCheckOutput build/PlatformCheck
    /// -platformCheckBackends Mono,IL2CPP</c> writes <c>build/PlatformCheck/Mono</c> and <c>build/PlatformCheck/IL2CPP</c>.
    /// </example>
    public static class PlatformCheckBuild
    {
        private const string k_Scene = "Assets/TestFixtures/PlatformCheck/PlatformCheck.unity";

        /// <summary>Creates the active build target's "Platform Check &lt;platform&gt;" profile, unless it exists.</summary>
        public static void CreateProfile()
        {
            Debug.Log("Platform check profile: " + AssetDatabase.GetAssetPath(FindOrCreateProfile(EditorUserBuildSettings.activeBuildTarget)));
            AssetDatabase.SaveAssets();
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(0);
            }
        }

        /// <summary>The command line entry point.</summary>
        public static void Build()
        {
            int failed = Build(Argument("-platformCheckOutput") ?? "Builds/PlatformCheck", Argument("-platformCheckBackends") ?? "Mono");
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(failed == 0 ? 0 : 1);
            }
        }

        /// <summary>Builds a player per backend (comma separated) into <c>output/backend</c>; returns how many failed.</summary>
        public static int Build(string output, string backendList)
        {
            string[] backends = backendList.Split(',', StringSplitOptions.RemoveEmptyEntries);
            int failed = 0;
            try
            {
                BuildProfile profile = BuildProfile.GetActiveBuildProfile();
                if (profile == null || !profile.name.StartsWith("Platform Check "))
                {
                    throw new InvalidOperationException("Activate a \"Platform Check <platform>\" build profile first (see CreateProfile).");
                }

                foreach (string backend in backends)
                {
                    failed += BuildOne(profile, backend.Trim(), Path.Combine(output, backend.Trim())) ? 0 : 1;
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                failed++;
            }

            return failed;
        }

        private static bool BuildOne(BuildProfile profile, string backend, string folder)
        {
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            NamedBuildTarget named = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target));
            PlayerSettings.SetScriptingBackend(named, backend == "IL2CPP" ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x);
            PlayerSettings.SetManagedStrippingLevel(named, ManagedStrippingLevel.High);
            if (target == BuildTarget.StandaloneOSX)
            {
                SetMacArchitecture("x64ARM64");
            }

            string location = Path.Combine(folder, target switch
            {
                BuildTarget.StandaloneWindows64 => "Check.exe",
                BuildTarget.StandaloneOSX => "Check.app",
                BuildTarget.StandaloneLinux64 => "Check.x86_64",
                BuildTarget.Android => "Check.apk",
                _ => "Check",
            });
            var result = ContentPlayerBuild.BuildPlayer(new BuildPlayerWithProfileOptions { buildProfile = profile, locationPathName = location });
            Debug.Log($"Platform check {target} {backend}: {(result.Succeeded ? "built" : "failed")} {result.Problem} {result.Content?.Message}");
            if (!result.Succeeded)
            {
                return false;
            }

            ProfileBuildResult dlc = result.Content.Profiles.First(p => p.ProfileName == "Dlc");
            if (target != BuildTarget.WebGL && target != BuildTarget.Android)
            {
                Copy(dlc.OutputFolder, Path.Combine(folder, "DLC", dlc.BuildName));
            }

            return true;
        }

        private static BuildProfile FindOrCreateProfile(BuildTarget target)
        {
            string platform = target switch
            {
                BuildTarget.StandaloneWindows64 => "Windows",
                BuildTarget.StandaloneOSX => "macOS",
                BuildTarget.StandaloneLinux64 => "Linux",
                BuildTarget.WebGL => "Web",
                _ => target.ToString(),
            };
            string name = "Platform Check " + platform;
            BuildProfile profile = AssetDatabase.FindAssets("t:BuildProfile")
                .Select(guid => AssetDatabase.LoadAssetAtPath<BuildProfile>(AssetDatabase.GUIDToAssetPath(guid)))
                .FirstOrDefault(p => p != null && p.name == name);
            if (profile != null)
            {
                return profile;
            }

            var module = BuildProfile.GetInstalledPlatformModules().First(p => p.displayName.TrimEnd('™') == platform);
            profile = BuildProfile.CreateBuildProfile(module.platformGuid, name, null);
            profile.overrideGlobalScenes = true;
            profile.scenes = new[] { new EditorBuildSettingsScene(k_Scene, true) };
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            ContentPlayerLink link = ContentPlayerLink.GetOrAdd(profile);
            link.SetMode(ContentProfiles.Find("Base"), ContentBuildMode.BuildAndInclude);
            link.SetMode(ContentProfiles.Find("Dlc"), ContentBuildMode.Build);
            // The web has no folders to scan, and on Android the game folder is inside the APK.
            link.SetScanFolders(target switch
            {
                BuildTarget.WebGL => new string[0],
                BuildTarget.Android => new[] { "{PersistentData}/DLC" },
                _ => new[] { "{GameFolder}/DLC", "{PersistentData}/DLC" },
            });
            return profile;
        }

        // Universal, so the player runs on Intel and Apple silicon runners and Macs. The setting is in the macOS
        // module's assembly, which isn't installed where the project is developed, so it's set by reflection.
        private static void SetMacArchitecture(string architecture)
        {
            PropertyInfo property = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEditor.OSXStandalone.UserBuildSettings"))
                .FirstOrDefault(t => t != null)
                ?.GetProperty("architecture", BindingFlags.Public | BindingFlags.Static);
            if (property == null)
            {
                throw new InvalidOperationException("UnityEditor.OSXStandalone.UserBuildSettings.architecture wasn't found: is the macOS module installed?");
            }

            property.SetValue(null, Enum.Parse(property.PropertyType, architecture));
            Debug.Log("Platform check macOS architecture: " + property.GetValue(null));
        }

        private static void Copy(string from, string to)
        {
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string destination = Path.Combine(to, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(file, destination, true);
            }
        }

        // The values after the option, up to the next option, joined with commas: GameCI's PowerShell on Windows
        // runners splits "Mono,IL2CPP" into two arguments.
        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, name);
            if (index < 0)
            {
                return null;
            }

            string[] values = args.Skip(index + 1).TakeWhile(a => !a.StartsWith("-")).ToArray();
            return values.Length > 0 ? string.Join(",", values) : null;
        }
    }
}
