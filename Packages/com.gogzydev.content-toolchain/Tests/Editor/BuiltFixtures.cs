using System;
using System.IO;
using UnityEditor;
using UnityEngine.TestTools;

namespace ContentToolchain.Tests
{
    /// <summary>
    /// Builds the fixture content profiles (<c>Assets/TestFixtures/Profiles</c>: Base, and Dlc into a DLC folder of its
    /// own) before a PlayMode run, and points editor Play mode at them: Base as a shipped directory, the DLC folder as a
    /// scan folder, as the Linux test build profiles set up their players. Runtime tests can't reference editor code, so
    /// they name this class by string.
    /// </summary>
    internal sealed class BuiltFixtures : IPrebuildSetup, IPostBuildCleanup
    {
        private const string k_Profiles = "Assets/TestFixtures/Profiles/";
        private const string k_Output = "Temp/ContentToolchainTests/Fixtures";

        public void Setup()
        {
            string lastResultPath = ContentBuildResult.LastResultPath;
            ContentBuildResult.LastResultPath = k_Output + "/LastBuild.json";
            try
            {
                var fixtureBase = AssetDatabase.LoadAssetAtPath<ContentProfile>(k_Profiles + "Base.asset");
                var fixtureDlc = AssetDatabase.LoadAssetAtPath<ContentProfile>(k_Profiles + "Dlc.asset");
                ContentBuildResult result = ContentBuilder.Build(new[] { fixtureBase, fixtureDlc });
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException("Building the test fixtures failed: " + string.Join("\n", result.Problems));
                }

                PlayModeStartup.SetOverride(new[] { result.Profiles[0].OutputFolder }, new[] { Path.GetDirectoryName(result.Profiles[1].OutputFolder) });
            }
            finally
            {
                ContentBuildResult.LastResultPath = lastResultPath;
            }
        }

        public void Cleanup()
        {
            PlayModeStartup.ClearOverride();
        }
    }
}
