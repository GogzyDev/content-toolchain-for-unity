using System.Collections.Generic;
using System.Linq;
using ContentToolchain.TestFixtures;
using NUnit.Framework;
using UnityEditor;
using Object = UnityEngine.Object;

namespace ContentToolchain.Tests
{
    /// <summary>
    /// Indexed content in the editor: the loaders over project content (in-memory indexes) give the answers
    /// <c>ContentToolchain.Tests.BuiltContentTests</c> expects from built content, and the mistakes in keys and values
    /// that stop a build are reported.
    /// </summary>
    internal sealed class IndexTests
    {
        private const string k_Weapons = "Assets/TestFixtures/Content/Base/Weapons";

        private readonly List<Object> m_Created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in m_Created)
            {
                Object.DestroyImmediate(created);
            }

            m_Created.Clear();
            EditorContentIndexes.Clear();
            ProjectContentBackend.ProfilesOverride = null;
            ProjectContentBackend.Refresh();
        }

        [Test]
        public void ProjectContent_LoadersGiveTheSameAnswersAsBuiltContent()
        {
            ContentProfile profile = DiscoveryTests.Profile(m_Created, new[] { (typeof(FixtureItem), ContentTypeMode.Root) }, DiscoveryTests.Folders(true, "Assets/TestFixtures/Content/Base"));
            profile.name = "Base";
            profile.EditableContentTypes.Add(new ContentType(TestScripts.Of(typeof(FixtureWeapon)), null, new[] { "category", "damage" }));
            ProjectContentBackend.ProfilesOverride = new List<ContentProfile> { profile };
            ProjectContentBackend.Refresh();

            // The same expectations as ContentToolchain.Tests.BuiltContentTests, against the project.
            using var items = new ContentLoader<FixtureItem>();
            using var weapons = new IndexedContentLoader<FixtureWeapon>();
            Assert.That(items.Roots.Select(r => r.name), Is.EqualTo(new[] { "Item_A", "Item_B" }));
            Assert.That(weapons.Count, Is.EqualTo(3));
            Assert.That(weapons.Load("axe"), Is.EqualTo(AssetDatabase.LoadMainAssetAtPath(k_Weapons + "/Axe.asset")));
            Assert.That(weapons.Where<WeaponCategory, int>("category", "damage", (c, d) => c == WeaponCategory.Melee && d > 10).Select(e => e.GetValue<string>("weaponId")), Is.EqualTo(new[] { "axe" }));
            Assert.That(() => weapons.Load("spear"), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("no FixtureWeapon has the key 'spear'"));
            Assert.That(() => weapons.Where<string>("damage", _ => true), Throws.ArgumentException.With.Message.Contains("has no String column 'damage'"));
        }

        private static IEnumerable<TestCaseData> KeyAndValueMistakes()
        {
            yield return new TestCaseData(typeof(TestIndexedAsset), null, new string[0], "marks 2 fields with [ContentKey]").SetName("Index_TwoKeyAttributes_IsAnError");
            yield return new TestCaseData(typeof(TestIndexedAsset), "nope", new string[0], "has no serialized field 'nope'").SetName("Index_MissingKeyField_IsAnError");
            yield return new TestCaseData(typeof(TestIndexedAsset), "plainKey", new string[0], "doesn't implement IEquatable").SetName("Index_StructKeyWithoutEquality_IsAWarning");
            yield return new TestCaseData(typeof(TestIndexedAsset), "id", new[] { "numbers" }, "array or a list").SetName("Index_ListValue_IsAnError");
            yield return new TestCaseData(typeof(TestIndexedAsset), "id", new[] { "texture" }, "reference to an asset").SetName("Index_AssetReferenceValue_IsAnError");
            yield return new TestCaseData(typeof(TestIndexedAsset), "id", new[] { "stats", "stats.level" }, null).SetName("Index_NestedValues_AreAccepted");
            yield return new TestCaseData(typeof(FixtureItem), null, new string[0], "has no key").SetName("Index_NoKey_IsAnError");
            yield return new TestCaseData(typeof(FixtureWeapon), "category", new string[0], "have the same key 'Melee'").SetName("Index_DuplicateKeys_AreAnError");
        }

        [TestCaseSource(nameof(KeyAndValueMistakes))]
        public void Index_ReportsKeyAndValueMistakes(System.Type type, string keyPath, string[] valuePaths, string expected)
        {
            var entry = new ContentType(TestScripts.Of(type), keyPath, valuePaths);
            List<string> weapons = type == typeof(FixtureWeapon) ? AssetDatabase.FindAssets("t:FixtureWeapon", new[] { k_Weapons }).Select(AssetDatabase.GUIDToAssetPath).ToList() : new List<string>();

            ContentIndexGenerator.Result result = ContentIndexGenerator.Generate(entry, weapons);
            if (result.Index != null)
            {
                Object.DestroyImmediate(result.Index);
            }

            IEnumerable<string> messages = result.Plan.Problems.Select(p => p.Message);
            Assert.That(messages, expected == null ? (NUnit.Framework.Constraints.IResolveConstraint)Is.Empty : Has.Some.Contains(expected));
        }
    }
}
