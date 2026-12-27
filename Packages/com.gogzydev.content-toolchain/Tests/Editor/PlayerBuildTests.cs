using System.Collections.Generic;
using System.IO;
using System.Linq;
using ContentToolchain.TestFixtures;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.TestTools;

namespace ContentToolchain.Tests
{
    /// <summary>
    /// Player builds with content, where they can be checked without building a player: the Build Profiles section and
    /// the Build button work in this Unity version (both rely on Unity internals; CI runs this on every change), the
    /// stripping scan reads the managed-reference entries Unity writes, generic ones included, and a player build that
    /// skipped its content step fails before building anything, saying how to fix it.
    /// </summary>
    internal sealed class PlayerBuildTests
    {
        private const string k_LinkedProfile = "Assets/Settings/Build Profiles/Linux Mono Tests.asset";
        private const string k_Temp = "Assets/ContentToolchainTestsTemp";

        [Test]
        public void PlayerIntegration_WorksInThisUnityVersion()
        {
            Assert.That(BuildProfileSection.IsAvailable, Is.True, "the Build Profiles window's Content section couldn't be registered; the console says which internal member changed");
            Assert.That(ContentPlayerBuild.HandlesBuildButton, Is.True, "the Build button's handler couldn't be wrapped");
        }

        [Test]
        public void Stripping_FindsTheManagedReferenceTypesContentUses()
        {
            var weapon = new ContentType(TestScripts.Of(typeof(FixtureWeapon)), null, new[] { "category", "damage" });
            List<string> weapons = AssetDatabase.FindAssets("t:FixtureWeapon", new[] { "Assets/TestFixtures/Content/Base" }).Select(AssetDatabase.GUIDToAssetPath).ToList();
            ContentIndex index = ContentIndexGenerator.Generate(weapon, weapons).Index;
            AssetDatabase.CreateFolder("Assets", Path.GetFileName(k_Temp));
            try
            {
                AssetDatabase.CreateAsset(index, k_Temp + "/Index.asset");
                AssetDatabase.SaveAssets();

                List<string> types = ManagedReferenceTypes.In(new[] { "Assets/TestFixtures/Content/Base/Item_A.asset", k_Temp + "/Index.asset" }, null);

                Assert.That(types, Is.SupersetOf(new[]
                {
                    "ContentToolchain.TestFixtures|ContentToolchain.TestFixtures.FixtureBurnEffect",
                    "ContentToolchain|ContentToolchain.ContentIndexColumn`1",
                    "ContentToolchain.TestFixtures|ContentToolchain.TestFixtures.WeaponCategory",
                }));
            }
            finally
            {
                AssetDatabase.DeleteAsset(k_Temp);
            }
        }

        [TestCase(BuildTarget.StandaloneLinux64, "{GameFolder}/DLC", false)]
        [TestCase(BuildTarget.Android, "{PersistentData}/DLC", false)]
        [TestCase(BuildTarget.Android, "{GameFolder}/DLC", true)]
        [TestCase(BuildTarget.iOS, "{GameFolder}/DLC", true)]
        [TestCase(BuildTarget.WebGL, "{PersistentData}/DLC", true)]
        [TestCase(BuildTarget.WebGL, "", false)]
        public void ScanFolders_ThatFindNothingOnThePlatform_AreReported(BuildTarget target, string folder, bool reported)
        {
            Assert.That(ScanFolderCheck.Problem(target, new[] { folder }) != null, Is.EqualTo(reported));
        }

        [Test]
        public void PlayerBuild_ThatSkippedItsContentStep_FailsSayingHowToFixIt()
        {
            BuildProfile previous = BuildProfile.GetActiveBuildProfile();
            var linked = AssetDatabase.LoadAssetAtPath<BuildProfile>(k_LinkedProfile);
            Assume.That(ContentPlayerLink.Of(linked)?.Built.Any(), Is.True, "the Linux test build profiles link the fixture content with a Build mode");
            // Unity logs the failure as an error or an exception depending on how the run started.
            var logged = new List<string>();
            void Capture(string message, string stackTrace, LogType type) => logged.Add(message);
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += Capture;
            try
            {
                BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerWithProfileOptions { buildProfile = linked, locationPathName = "Temp/ContentToolchainTests/Player/Player" });

                // A build stopped while preparing reports Unknown rather than Failed.
                Assert.That(report.summary.result, Is.Not.EqualTo(BuildResult.Succeeded));
                Assert.That(logged, Has.Some.Contains("this build skipped that step. Build with the Build button, ContentPlayerBuild.BuildPlayer"));
            }
            finally
            {
                Application.logMessageReceived -= Capture;
                if (BuildProfile.GetActiveBuildProfile() != previous)
                {
                    BuildProfile.SetActiveBuildProfile(previous);
                }
            }
        }
    }
}
