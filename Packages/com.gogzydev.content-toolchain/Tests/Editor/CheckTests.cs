using System;
using System.Collections.Generic;
using System.Linq;
using ContentToolchain.TestFixtures;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ContentToolchain.Tests
{
    /// <summary>The built-in checks catch the reference's setup mistakes; a project's own check runs too.</summary>
    internal sealed class CheckTests
    {
        private const string k_Content = "Assets/TestFixtures/Content";

        private readonly List<Object> m_Created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            TestCheck.Enabled = false;
            foreach (Object created in m_Created)
            {
                Object.DestroyImmediate(created);
            }

            m_Created.Clear();
        }

        private static readonly (Type, ContentTypeMode)[] k_Items = { (typeof(FixtureItem), ContentTypeMode.Root) };

        private static IEnumerable<TestCaseData> Mistakes()
        {
            TestCaseData Case(string name, Action<ContentProfile> setup, CheckSeverity severity, string message)
            {
                return new TestCaseData(setup, severity, message).SetName(name);
            }

            yield return Case("Build name not a folder name", p => p.SetBuildName("Base/Dlc"), CheckSeverity.Error, "can't be used as a folder name");
            yield return Case("No content types", p => p.EditableContentTypes.Clear(), CheckSeverity.Error, "no content types");
            yield return Case("Editor-only type", p => p.EditableContentTypes.Add(new ContentType(TestScripts.Of(typeof(TestEditorOnlyAsset)), ContentTypeMode.Root)), CheckSeverity.Error, "editor-only");
            yield return Case("Type listed twice", p => p.EditableContentTypes.Add(p.ContentTypes[0]), CheckSeverity.Error, "listed twice");
            yield return Case("Empty type entry", p => p.EditableContentTypes.Add(default), CheckSeverity.Warning, "content type entry is empty");
            yield return Case("No Include rules", p => p.EditableIncludeRules.Clear(), CheckSeverity.Error, "no Include rules");
            yield return Case("Folders rule without folders", p => p.EditableIncludeRules.Add(new FoldersRule()), CheckSeverity.Error, "no folders to search");
            yield return Case("Overlapping folders", p => p.EditableIncludeRules.Add(DiscoveryTests.Folders(true, k_Content, k_Content + "/Base")), CheckSeverity.Warning, "overlap");
            yield return Case("Sub-asset listed", p =>
            {
                var rule = new AssetListRule();
                rule.EditableAssets.Add(UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/TestFixtures/Other/Bundle.asset").OfType<FixtureItem>().Single());
                p.EditableIncludeRules.Add(rule);
            }, CheckSeverity.Error, "sub-asset");
            yield return Case("Asset of another type listed", p => p.EditableIncludeRules.Add(DiscoveryTests.AssetList(k_Content + "/Base/Creatures/Wolf.asset")), CheckSeverity.Warning, "so it's ignored");
            yield return Case("Nothing found", p =>
            {
                p.EditableIncludeRules.Clear();
                p.EditableIncludeRules.Add(DiscoveryTests.Folders(true, k_Content + "/Base/Creatures"));
            }, CheckSeverity.Warning, "find no assets");
            yield return Case("Rule throws", p => p.EditableIncludeRules.Add(new TestThrowingRule()), CheckSeverity.Error, "failed with InvalidOperationException");
            yield return Case("Rule class missing", p => p.EditableIncludeRules.Add(null), CheckSeverity.Warning, "class is missing");
            yield return Case("Only Types outside the content types", p =>
            {
                var rule = new EverywhereRule();
                rule.EditableOnlyTypes.Add(TestScripts.Of(typeof(FixtureCreature)));
                p.EditableIncludeRules.Add(rule);
            }, CheckSeverity.Error, "isn't one of the profile's content types");
        }

        [TestCaseSource(nameof(Mistakes))]
        public void BuiltInChecks_CatchSetupMistakes(Action<ContentProfile> setup, CheckSeverity severity, string message)
        {
            ContentProfile profile = DiscoveryTests.Profile(m_Created, k_Items, new EverywhereRule());
            Assert.That(ContentChecks.Run(profile).Issues, Is.Empty, "the valid profile has issues");
            setup(profile);
            if (message.StartsWith("failed with"))
            {
                LogAssert.Expect(LogType.Exception, "InvalidOperationException: broken on purpose");
            }

            CheckReport report = ContentChecks.Run(profile);

            Assert.That(report.Issues.Where(i => i.Severity == severity).Select(i => i.Message), Has.Some.Contains(message));
            Assert.That(report.HasErrors, Is.EqualTo(severity == CheckSeverity.Error));
        }

        [Test]
        public void TogetherCheck_CatchesSameBuildNameAndSharedAssets()
        {
            ContentProfile a = DiscoveryTests.Profile(m_Created, k_Items, DiscoveryTests.Folders(true, k_Content + "/Base"));
            ContentProfile b = DiscoveryTests.Profile(m_Created, k_Items, DiscoveryTests.AssetList(k_Content + "/Base/Item_A.asset"));
            a.SetBuildName("Base");
            b.SetBuildName("base");

            List<string> errors = ContentChecks.Run(new[] { a, b }).Issues.Where(i => i.Severity == CheckSeverity.Error).Select(i => i.Message).ToList();

            Assert.That(errors, Has.Some.Contains("the same build name"));
            Assert.That(errors, Has.Some.Contains("both take 1 asset(s)").And.Contains("Item_A.asset"));
        }

        [TestCase(typeof(FixtureItem), true)]
        [TestCase(typeof(FixtureWeapon), true)]
        [TestCase(typeof(TestEditorOnlyAsset), false)]
        [TestCase(typeof(GameObject), false)]
        [TestCase(null, false)]
        public void ContentTypes_AreRuntimeScriptableObjects(Type type, bool valid)
        {
            Assert.That(ContentTypes.IsValid(type, out string reason), Is.EqualTo(valid), reason);
        }

        [Test]
        public void ProjectCheck_Runs()
        {
            Assert.That(ContentChecks.CheckTypes(), Does.Contain(typeof(TestCheck)));
            TestCheck.Enabled = true;
            ContentProfile profile = DiscoveryTests.Profile(m_Created, k_Items, DiscoveryTests.Folders(false, k_Content + "/Base"));

            CheckIssue issue = ContentChecks.Run(profile).Issues.Single();

            Assert.That(issue.Message, Is.EqualTo("test check saw 2 asset(s)."));
            Assert.That(issue.Profile, Is.SameAs(profile));
            Assert.That(issue.ToString(), Does.StartWith("Content profile 'Test Profile': "));
        }

        [TestCase("Assets/Settings/Content Profiles", true)]
        [TestCase("Assets", true)]
        [TestCase("Assets/Settings/", true)]
        [TestCase("Packages/com.studio.content", false)]
        [TestCase("Builds/Profiles", false)]
        [TestCase("Assets/../Profiles", false)]
        [TestCase("AssetsExtra/Profiles", false)]
        public void ProfileFolder_MustBeInsideAssets(string folder, bool valid)
        {
            Assert.That(ContentToolchainSettings.ValidateProfileFolder(folder), valid ? Is.Null : Is.Not.Null);
        }
    }
}
