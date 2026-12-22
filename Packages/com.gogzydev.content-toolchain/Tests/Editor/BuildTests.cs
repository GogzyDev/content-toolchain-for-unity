using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ContentToolchain.TestFixtures;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ContentToolchain.Tests
{
    /// <summary>
    /// Content builds of the fixtures for the active target: the output layout and build info, an Indexed type built
    /// through its index, assets shared by two directories found before and after building, rebuilding one profile, and
    /// the rules for replacing output folders.
    /// The two directories are built once for the fixture; Unity's build takes a few seconds.
    /// </summary>
    internal sealed class BuildTests
    {
        private const string k_Content = "Assets/TestFixtures/Content";
        private const string k_Temp = "Temp/ContentToolchainTests";
        private const string k_Icon = k_Content + "/Shared/Icon.png";
        private const string k_Portrait = k_Content + "/Shared/Portrait.png";

        private readonly List<Object> m_Created = new List<Object>();
        private string m_LastResultPath;
        private string m_HistoryFolder;
        private ContentProfile m_Base;
        private ContentProfile m_Dlc;
        private ContentBuildResult m_Result;
        private List<string> m_RootsSeenByHandler;
        private readonly Dictionary<string, Dictionary<string, string>> m_Predicted = new Dictionary<string, Dictionary<string, string>>();

        [OneTimeSetUp]
        public void BuildFixtures()
        {
            m_LastResultPath = ContentBuildResult.LastResultPath;
            m_HistoryFolder = ContentBuildHistory.Folder;
            ContentBuildResult.LastResultPath = k_Temp + "/LastBuild.json";
            ContentBuildHistory.Folder = k_Temp + "/History";
            DeleteTemp();

            m_Base = Profile("Base", (typeof(FixtureItem), ContentTypeMode.Root), (typeof(FixtureCreature), ContentTypeMode.Root));
            m_Base.EditableContentTypes.Add(new ContentType(TestScripts.Of(typeof(FixtureWeapon)), ContentTypeMode.Indexed));
            m_Base.EditableIncludeRules.Add(DiscoveryTests.Folders(true, k_Content + "/Base"));
            m_Dlc = Profile("Dlc", (typeof(FixtureItem), ContentTypeMode.Root));
            m_Dlc.EditableIncludeRules.Add(DiscoveryTests.Folders(true, k_Content + "/Dlc"));

            // An earlier build of another profile under the same build name is the same directory, not a duplicate (regression).
            ContentBuildHistory.Save(new ContentBuildHistory.Entry
            {
                ProfileGuid = AssetDatabase.AssetPathToGUID("Assets/TestFixtures/Profiles/Base.asset"),
                BuildName = "Base",
                BuildTarget = EditorUserBuildSettings.activeBuildTarget.ToString(),
                Assets = { k_Content + "/Base/Item_A.asset" },
            });

            ContentBuildEvents.ProfileBuilding += DropItemB;
            try
            {
                m_Result = ContentBuilder.Build(new[] { m_Base, m_Dlc });
            }
            finally
            {
                ContentBuildEvents.ProfileBuilding -= DropItemB;
            }
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            foreach (Object created in m_Created)
            {
                Object.DestroyImmediate(created);
            }

            ContentBuildResult.LastResultPath = m_LastResultPath;
            ContentBuildHistory.Folder = m_HistoryFolder;
            DeleteTemp();
        }

        // Predicts here because the generated index roots exist only while the build runs.
        private void DropItemB(ProfileBuildingEventArgs args)
        {
            if (args.Profile == m_Base)
            {
                m_RootsSeenByHandler = args.Roots.ToList();
                args.Roots.Remove(k_Content + "/Base/Item_B.asset");
            }

            args.Metadata["edition"] = args.Profile.BuildName + " edition";

            m_Predicted[args.Profile.BuildName] = DependencyPrediction.Predict(args.Roots, args.BuildTarget, null);
        }

        [Test]
        public void Build_WritesEachDirectoryWithBuildInfo_AndFindsTheSharedAssetBeforeAndAfter()
        {
            Assert.That(m_Result.Succeeded, Is.True, string.Join("\n", m_Result.Problems));
            Assert.That(m_Result.Profiles.Select(p => p.BuildName), Is.EqualTo(new[] { "Base", "Dlc" }));
            Assert.That(m_RootsSeenByHandler, Has.Member(k_Content + "/Base/Item_B.asset"));

            ProfileBuildResult built = m_Result.Profiles[0];
            Assert.That(built.Roots.Where(r => !GeneratedAssets.Contains(r)), Is.EquivalentTo(new[] { "Item_A", "Wolf" }.Select(Find)), "the handler removed Item_B");
            Assert.That(built.Roots.Where(GeneratedAssets.Contains).Count(), Is.EqualTo(1), "the weapons' index is their only root");
            Assert.That(built.Assets, Has.Member(Find("Axe")).And.Member(Find("Bow")).And.Member(Find("Sword")), "indexed weapons ship as separately loadable objects");
            Assert.That(AssetDatabase.IsValidFolder(GeneratedAssets.FOLDER), Is.False);
            Assert.That(built.OutputFolder, Does.EndWith($"{k_Temp}/{EditorUserBuildSettings.activeBuildTarget}/Base"));
            Assert.That(built.Files, Has.Member(ContentBuildInfo.FILE_NAME).And.Member("content0.archive"));
            Assert.That(Directory.Exists(built.OutputFolder + ".building"), Is.False);

            ContentBuildInfo info = ContentBuildInfo.FromJson(File.ReadAllText(Path.Combine(built.OutputFolder, ContentBuildInfo.FILE_NAME)));
            Assert.That(info.BuildName, Is.EqualTo("Base"));
            Assert.That(info.BuildTarget, Is.EqualTo(EditorUserBuildSettings.activeBuildTarget.ToString()));
            Assert.That(info.WriteTypeTrees, Is.True);
            Assert.That(info.Metadata["edition"], Is.EqualTo("Base edition"), "metadata from a ProfileBuilding handler is saved");

            // The Loadable portrait ships as its own object; the icon is in both directories.
            Assert.That(built.Assets, Has.Member(k_Portrait).And.Member(k_Icon));
            Assert.That(m_Result.PredictionExact, Is.True);
            Assert.That(m_Result.PredictedDuplicates.Where(d => !d.IsPackageAsset).Select(d => d.AssetPath), Is.EqualTo(new[] { k_Icon }));
            Assert.That(m_Result.Duplicates.Where(d => !d.IsPackageAsset).Select(d => d.AssetPath), Is.EqualTo(new[] { k_Icon }));
            ContentDuplicate predicted = m_Result.PredictedDuplicates.First(d => d.AssetPath == k_Icon);
            Assert.That(predicted.BuildNames, Is.EqualTo(new[] { "Base", "Dlc" }));
            Assert.That(predicted.PulledInBy, Is.EqualTo(new[] { Find("Item_A"), Find("Item_Dlc") }));
        }

        [Test]
        public void Prediction_MatchesWhatEachDirectoryContains()
        {
            foreach (ProfileBuildResult built in m_Result.Profiles)
            {
                Assert.That(m_Predicted[built.BuildName].Keys, Is.EquivalentTo(built.Assets), built.BuildName);
            }
        }

        [Test]
        public void Rebuild_ReplacesOnlyItsOwnOutput()
        {
            string dlcFolder = m_Result.Profiles[1].OutputFolder;
            Dictionary<string, DateTime> dlcFiles = Directory.GetFiles(dlcFolder).ToDictionary(f => f, File.GetLastWriteTimeUtc);
            m_Base.EditableExcludeRules.Add(DiscoveryTests.AssetList(Find("Wolf")));
            try
            {
                ContentBuildResult rebuilt = ContentBuilder.Build(m_Base);

                Assert.That(rebuilt.Succeeded, Is.True, string.Join("\n", rebuilt.Problems));
                Assert.That(rebuilt.Profiles.Single().Roots, Does.Not.Contain(Find("Wolf")));
                Assert.That(rebuilt.Profiles.Single().Assets, Does.Not.Contain(k_Portrait));
                Assert.That(Directory.GetFiles(dlcFolder).ToDictionary(f => f, File.GetLastWriteTimeUtc), Is.EqualTo(dlcFiles));
            }
            finally
            {
                m_Base.EditableExcludeRules.Clear();
            }
        }

        // What the Unity CLI's build and status commands report.
        [Test]
        public void BuildRecord_DescribesTheBuild()
        {
            ContentCommandRecords.BuildRecord record = ContentCommandRecords.Build(m_Result);

            Assert.That(record.succeeded, Is.True);
            Assert.That(record.profiles.Select(p => p.buildName), Is.EqualTo(new[] { "Base", "Dlc" }));
            Assert.That(record.profiles.All(p => p.size > 0 && p.outputFolder.Length > 0), Is.True);
            Assert.That(record.duplicates.Single(d => d.assetPath == k_Icon).buildNames, Is.EqualTo(new[] { "Base", "Dlc" }));
        }

        [TestCase(true, TestName = "BuildStartingHandler_CanStopTheBuild")]
        [TestCase(false, TestName = "ProfileBuildingHandler_CanStopTheBuild")]
        public void Handler_CanStopTheBuild(bool beforeStarting)
        {
            void StopAll(BuildStartingEventArgs args) => args.Fail("stopped by the test");
            void StopProfile(ProfileBuildingEventArgs args) => args.Fail("stopped by the test");
            if (beforeStarting)
            {
                ContentBuildEvents.BuildStarting += StopAll;
            }
            else
            {
                ContentBuildEvents.ProfileBuilding += StopProfile;
            }

            try
            {
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("stopped by the test"));
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Nothing was built"));
                ContentBuildResult result = ContentBuilder.Build(m_Dlc);

                Assert.That(result.Succeeded, Is.False);
                Assert.That(result.Profiles, Is.Empty);
            }
            finally
            {
                ContentBuildEvents.BuildStarting -= StopAll;
                ContentBuildEvents.ProfileBuilding -= StopProfile;
            }
        }

        // Output paths are relative to the project folder; each token is replaced.
        [TestCase("Builds/{Platform}/{Name}", "Builds/Linux/Base")]
        [TestCase("Builds/{Version}/{BuildProfile}/{Name}", "Builds/1.2/Release/Base")]
        [TestCase("  Builds\\{Name}\\  ", "Builds/Base")]
        [TestCase("Builds/{name}", "Builds/{name}")]
        public void OutputPath_ReplacesTokens(string template, string expected)
        {
            string resolved = ContentOutputPath.Resolve(template, "Linux", "Base", "1.2", "Release");

            Assert.That(resolved, Is.EqualTo($"{ContentOutputPath.ProjectFolder}/{expected}"));
        }

        [TestCase("", null, ExpectedResult = true, TestName = "OutputFolder_MissingFolder_IsReplaced")]
        [TestCase("", "", ExpectedResult = true, TestName = "OutputFolder_EmptyFolder_IsReplaced")]
        [TestCase("", ContentBuildInfo.FILE_NAME, ExpectedResult = true, TestName = "OutputFolder_OurBuild_IsReplaced")]
        [TestCase("", "BuildManifestHash.txt", ExpectedResult = true, TestName = "OutputFolder_UnityContentBuild_IsReplaced")]
        [TestCase("", "notes.txt", ExpectedResult = false, TestName = "OutputFolder_OtherFiles_AreKept")]
        [TestCase("Assets/", null, ExpectedResult = false, TestName = "OutputFolder_InsideAssets_IsRefused")]
        public bool OutputFolder_IsReplacedOnlyWhenSafe(string under, string file)
        {
            string folder = Path.GetFullPath(under.Length > 0 ? $"{under}ContentToolchainTestsOutput" : $"{k_Temp}/Output-{file}");
            if (file != null && under.Length == 0)
            {
                Directory.CreateDirectory(folder);
                if (file.Length > 0)
                {
                    File.WriteAllText(Path.Combine(folder, file), "x");
                }
            }

            return ContentBuilder.CheckOutputFolder(folder.Replace('\\', '/')) == null;
        }

        private ContentProfile Profile(string buildName, params (Type Type, ContentTypeMode Mode)[] types)
        {
            ContentProfile profile = DiscoveryTests.Profile(m_Created, types);
            profile.name = buildName;
            profile.SetOutput(k_Temp + "/{Platform}/{Name}");
            return profile;
        }

        private static string Find(string name)
        {
            return AssetDatabase.FindAssets(name, new[] { k_Content }).Select(AssetDatabase.GUIDToAssetPath).Single(p => Path.GetFileNameWithoutExtension(p) == name);
        }

        private static void DeleteTemp()
        {
            if (Directory.Exists(k_Temp))
            {
                Directory.Delete(k_Temp, true);
            }
        }
    }
}
