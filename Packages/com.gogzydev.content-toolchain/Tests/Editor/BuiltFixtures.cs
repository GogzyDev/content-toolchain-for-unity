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
    /// Builds the fixture content for runtime tests into StreamingAssets before a PlayMode run (in the editor or a
    /// player) and removes it afterwards. Runtime tests can't reference editor code, so they name this class by string.
    /// </summary>
    internal sealed class BuiltFixtures : IPrebuildSetup, IPostBuildCleanup
    {
        private const string k_StreamingAssets = "Assets/StreamingAssets";
        // The folder BuiltIndexTests.FOLDER names; the runtime tests and these don't reference each other.
        private const string k_Folder = k_StreamingAssets + "/ContentToolchainTests";
        private const string k_Output = "Temp/ContentToolchainTests/Fixtures";

        public void Setup()
        {
            var created = new List<Object>();
            string lastResultPath = ContentBuildResult.LastResultPath;
            ContentBuildResult.LastResultPath = k_Output + "/LastBuild.json";
            try
            {
                ContentProfile profile = DiscoveryTests.Profile(created, new (Type, ContentTypeMode)[] { (typeof(FixtureCreature), ContentTypeMode.Root) }, DiscoveryTests.Folders(true, "Assets/TestFixtures/Content/Base"));
                profile.name = "Base";
                profile.EditableContentTypes.Add(new ContentType(TestScripts.Of(typeof(FixtureWeapon)), null, new[] { "category", "damage" }));
                profile.SetOutput(k_Output + "/{Name}");

                ContentBuildResult result = ContentBuilder.Build(profile);
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException("Building the test fixtures failed: " + string.Join("\n", result.Problems));
                }

                Cleanup();
                CopyFolder(result.Profiles[0].OutputFolder, Path.Combine(k_Folder, "Base"));
                AssetDatabase.Refresh();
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
            if (AssetDatabase.IsValidFolder(k_Folder))
            {
                AssetDatabase.DeleteAsset(k_Folder);
            }

            if (AssetDatabase.IsValidFolder(k_StreamingAssets) && !Directory.EnumerateFileSystemEntries(k_StreamingAssets).Any())
            {
                AssetDatabase.DeleteAsset(k_StreamingAssets);
            }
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
