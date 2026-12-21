using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using ContentToolchain.TestFixtures;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Search;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ContentToolchain.Tests
{
    /// <summary>
    /// Discovery on the fixtures in Assets/TestFixtures: each built-in rule, Include minus Exclude, the most specific
    /// content type, reasons, and a project's own rule.
    /// </summary>
    internal sealed class DiscoveryTests
    {
        private const string k_Content = "Assets/TestFixtures/Content";
        private const string k_Other = "Assets/TestFixtures/Other";

        private readonly List<Object> m_Created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in m_Created)
            {
                Object.DestroyImmediate(created);
            }

            m_Created.Clear();
        }

        /// <summary>A profile that isn't saved, with the given content types and Include rules.</summary>
        internal static ContentProfile Profile(List<Object> created, (Type Type, ContentTypeMode Mode)[] types, params DiscoveryRule[] include)
        {
            var profile = ScriptableObject.CreateInstance<ContentProfile>();
            profile.name = "Test Profile";
            created.Add(profile);
            profile.EditableContentTypes.AddRange(types.Select(t => new ContentType(TestScripts.Of(t.Type), t.Mode)));
            profile.EditableIncludeRules.Clear();
            profile.EditableIncludeRules.AddRange(include);
            return profile;
        }

        internal static FoldersRule Folders(bool subfolders, params string[] folders)
        {
            var rule = new FoldersRule();
            rule.EditableFolders.AddRange(folders.Select(f => new ContentFolder(AssetDatabase.LoadAssetAtPath<DefaultAsset>(f))));
            rule.SetIncludeSubfolders(subfolders);
            return rule;
        }

        internal static AssetListRule AssetList(params string[] paths)
        {
            var rule = new AssetListRule();
            rule.EditableAssets.AddRange(paths.Select(p => AssetDatabase.LoadMainAssetAtPath(p) as ScriptableObject));
            return rule;
        }

        private static IEnumerable<TestCaseData> BuiltInRules()
        {
            yield return new TestCaseData(new EverywhereRule(), new[] { "Axe", "Bow", "Bundle", "Item_A", "Item_B", "Item_Dlc", "Item_Other", "Sword", "Wolf" }).SetName("Everywhere");
            yield return new TestCaseData(Folders(true, k_Content + "/Base"), new[] { "Axe", "Bow", "Item_A", "Item_B", "Sword", "Wolf" }).SetName("Folders, with subfolders");
            yield return new TestCaseData(Folders(false, k_Content + "/Base"), new[] { "Item_A", "Item_B" }).SetName("Folders, without subfolders");
            var pattern = new FolderPatternRule();
            pattern.SetPattern("**/Dlc/*");
            yield return new TestCaseData(pattern, new[] { "Item_Dlc" }).SetName("Folder pattern");
            yield return new TestCaseData(AssetList(k_Content + "/Base/Item_A.asset", k_Content + "/Base/Creatures/Wolf.asset"), new[] { "Item_A", "Wolf" }).SetName("Asset list");
            var any = new LabelsRule();
            any.EditableLabels.Add("ct-base");
            yield return new TestCaseData(any, new[] { "Item_A", "Sword", "Wolf" }).SetName("Labels, any");
            var all = new LabelsRule();
            all.EditableLabels.AddRange(new[] { "CT-BASE", "ct-weapon" });
            all.SetMatch(LabelsRule.Match.All);
            yield return new TestCaseData(all, new[] { "Sword" }).SetName("Labels, all, any case");
        }

        [TestCaseSource(nameof(BuiltInRules))]
        public void BuiltInRule_FindsItsFixtures(DiscoveryRule rule, string[] expected)
        {
            ContentProfile profile = Profile(m_Created, new[] { (typeof(FixtureItem), ContentTypeMode.Root), (typeof(FixtureCreature), ContentTypeMode.Root) }, rule);

            DiscoveryResult result = profile.Discover();

            Assert.That(result.Problems.Select(p => p.Message), Is.Empty);
            Assert.That(result.Assets.Select(a => System.IO.Path.GetFileNameWithoutExtension(a.Path)), Is.EquivalentTo(expected));
        }

        // Unity's search index takes in new assets a moment after import (about a second here, longer on a CI runner
        // with an older cached index), as the rule documents: wait for it, then check the rule.
        [UnityTest]
        public IEnumerator SearchQueryRule_FindsItsFixtures_OnceTheIndexHasThem()
        {
            const string query = "p: t:FixtureWeapon";
            var waited = Stopwatch.StartNew();
            while (SearchService.Request(query, SearchFlags.Synchronous).Count < 3 && waited.Elapsed.TotalSeconds < 30)
            {
                yield return null;
            }

            var search = new SearchQueryRule();
            search.SetQuery(query);
            BuiltInRule_FindsItsFixtures(search, new[] { "Axe", "Bow", "Sword" });
        }

        [Test]
        public void Discovery_TakesIncludesMinusExcludes_WithTheMostSpecificTypeAndReasons()
        {
            var weaponsOnly = new EverywhereRule();
            weaponsOnly.EditableOnlyTypes.Add(TestScripts.Of(typeof(FixtureWeapon)));
            ContentProfile profile = Profile(m_Created, new[] { (typeof(FixtureItem), ContentTypeMode.Root), (typeof(FixtureWeapon), ContentTypeMode.Indexed) },
                Folders(false, k_Content + "/Base", k_Content + "/Base/Weapons"), weaponsOnly);
            profile.EditableExcludeRules.Add(AssetList(k_Content + "/Base/Item_B.asset"));

            DiscoveryResult result = profile.Discover();

            Assert.That(result.Assets.Select(a => System.IO.Path.GetFileNameWithoutExtension(a.Path)), Is.EqualTo(new[] { "Item_A", "Axe", "Bow", "Sword" }));
            DiscoveredAsset sword = result.Assets.Single(a => a.Path.EndsWith("/Sword.asset"));
            Assert.That(sword.ContentType.Type, Is.EqualTo(typeof(FixtureWeapon)));
            Assert.That(sword.ContentType.Mode, Is.EqualTo(ContentTypeMode.Indexed));
            Assert.That(sword.Reasons, Is.EqualTo(new[] { "Folders: in " + k_Content + "/Base/Weapons", "Everywhere" }));
            Assert.That(result.Assets[0].ContentType.Type, Is.EqualTo(typeof(FixtureItem)));
            Assert.That(result.Excluded.Single().ExcludedBy, Is.EqualTo(new[] { "Asset List: listed" }));
            Assert.That(result.Problems.Select(p => p.Message), Has.Some.Contains("overlap"));
        }

        [Test]
        public void ProjectRule_IsOfferedAndWorks()
        {
            Assert.That(DiscoveryRuleList.RuleTypes(), Does.Contain(typeof(TestPathRule)));
            Assert.That(DiscoveryRuleList.RuleTypes(), Does.Contain(typeof(EverywhereRule)));

            var rule = new TestPathRule { Path = k_Other + "/Item_Other.asset" };
            ContentProfile profile = Profile(m_Created, new[] { (typeof(FixtureItem), ContentTypeMode.Root) }, rule);

            DiscoveredAsset asset = profile.Discover().Assets.Single();

            Assert.That(asset.Path, Is.EqualTo(rule.Path));
            Assert.That(asset.Reasons, Is.EqualTo(new[] { "Test Path: named by the test" }));
        }

        [TestCase("**/Content", "Assets/Game/Content", true)]
        [TestCase("**/Content", "Content", true)]
        [TestCase("**/Content", "Assets/Content/Sub", false)]
        [TestCase("**/content", "Assets/CONTENT", true)]
        [TestCase("Assets/Content", "Assets/ContentExtra", false)]
        [TestCase("Assets/*/Data", "Assets/Game/Data", true)]
        [TestCase("Assets/*/Data", "Assets/Game/Sub/Data", false)]
        [TestCase("Assets/**/Data", "Assets/Data", true)]
        [TestCase("Assets/**", "Assets", true)]
        [TestCase("Assets/Dlc?", "Assets/Dlc2", true)]
        public void FolderPattern_MatchesWholeFolderPaths(string pattern, string folder, bool expected)
        {
            Assert.That(FolderGlob.ToRegex(pattern).IsMatch(folder), Is.EqualTo(expected));
        }
    }
}
