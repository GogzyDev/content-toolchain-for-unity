using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ContentToolchain.TestFixtures;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ContentToolchain.Tests
{
    /// <summary>
    /// Builds the fixture content for the runtime tests before a PlayMode run, in the editor or a player: Base into the
    /// shipped StreamingAssets folder (so a player ships it and editor Play mode registers it as shipped), and Dlc into
    /// a folder of its own for tests to register at runtime. Removes both afterwards. Runtime tests can't reference
    /// editor code, so they name this class by string.
    /// </summary>
    internal sealed class BuiltFixtures : IPrebuildSetup, IPostBuildCleanup
    {
        // Must match BuiltContentTests.DLC_FOLDER; the runtime tests and these don't reference each other.
        private const string k_DlcFolder = "Assets/StreamingAssets/ContentToolchainTests";
        private const string k_Content = "Assets/TestFixtures/Content";
        private const string k_Output = "Temp/ContentToolchainTests/Fixtures";

        private static string ShippedFolder => "Assets/StreamingAssets/" + ContentToolchainSettings.instance.StreamingAssetsFolder;

        public void Setup()
        {
            var created = new List<Object>();
            string lastResultPath = ContentBuildResult.LastResultPath;
            ContentBuildResult.LastResultPath = k_Output + "/LastBuild.json";
            try
            {
                ContentProfile fixtureBase = Profile(created, "Base", k_Content + "/Base", typeof(FixtureItem), typeof(FixtureCreature), typeof(FixtureLevel));
                ContentProfile fixtureDlc = Profile(created, "Dlc", k_Content + "/Dlc", typeof(FixtureItem));
                ContentBuildResult result = ContentBuilder.Build(new[] { fixtureBase, fixtureDlc }, new ContentBuildOptions());
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException("Building the test fixtures failed: " + string.Join("\n", result.Problems));
                }

                Cleanup();
                CopyFolder(result.Profiles[0].OutputFolder, Path.Combine(ShippedFolder, "Base"));
                CopyFolder(result.Profiles[1].OutputFolder, Path.Combine(k_DlcFolder, "Dlc"));
                AssetDatabase.Refresh();
                PlayModeStartup.SetOverride(new[] { Path.GetFullPath(Path.Combine(ShippedFolder, "Base")) });
            }
            finally
            {
                ContentBuildResult.LastResultPath = lastResultPath;
                foreach (Object item in created)
                {
                    Object.DestroyImmediate(item);
                }
            }
        }

        public void Cleanup()
        {
            PlayModeStartup.ClearOverride();
            foreach (string folder in new[] { ShippedFolder + "/Base", k_DlcFolder, ShippedFolder, "Assets/StreamingAssets" })
            {
                bool ours = folder.EndsWith("/Base") || folder == k_DlcFolder;
                if (AssetDatabase.IsValidFolder(folder) && (ours || !Directory.EnumerateFileSystemEntries(folder).Any()))
                {
                    AssetDatabase.DeleteAsset(folder);
                }
            }
        }

        private static ContentProfile Profile(List<Object> created, string name, string folder, params Type[] roots)
        {
            ContentProfile profile = DiscoveryTests.Profile(created, roots.Select(t => (t, ContentTypeMode.Root)).ToArray(), DiscoveryTests.Folders(true, folder));
            profile.name = name;
            profile.EditableContentTypes.Add(new ContentType(TestScripts.Of(typeof(FixtureWeapon)), null, new[] { "category", "damage" }));
            profile.SetOutput(k_Output + "/{Name}");
            return profile;
        }

        private static void CopyFolder(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string file in Directory.GetFiles(from))
            {
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
            }
        }
    }
}
