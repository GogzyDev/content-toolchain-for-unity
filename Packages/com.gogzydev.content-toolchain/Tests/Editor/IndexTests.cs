using System.Collections.Generic;
using System.Linq;
using ContentToolchain.TestFixtures;
using NUnit.Framework;
using UnityEditor;
using Object = UnityEngine.Object;

namespace ContentToolchain.Tests
{
    /// <summary>
    /// Content indexes made from the fixtures in memory, as Play mode uses them: key lookups, queries over baked values,
    /// and the mistakes in keys and values that stop a build. The same expectations run against a built index in
    /// <c>ContentToolchain.Tests.IndexTests</c>.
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
        }

        [Test]
        public void EditorIndex_FindsByKeyAndAnswersQueries()
        {
            ContentProfile profile = DiscoveryTests.Profile(m_Created, new (System.Type, ContentTypeMode)[0], DiscoveryTests.Folders(true, k_Weapons));
            profile.EditableContentTypes.Add(new ContentType(TestScripts.Of(typeof(FixtureWeapon)), null, new[] { "category", "damage" }));

            ContentIndex index = EditorContentIndexes.Get(profile, typeof(FixtureWeapon));

            Assert.That(index.Count, Is.EqualTo(3));
            Assert.That(index.ContentType, Is.EqualTo(typeof(FixtureWeapon)));
            Assert.That(index.Columns.Select(c => c.Name), Is.EqualTo(new[] { "weaponId", "category", "damage" }));
            Assert.That(index.TryFind("axe", out int axe), Is.True);
            Assert.That(index.TryFind("spear", out _), Is.False);
            Assert.That(LoadableObjectIdEditorUtility.LoadableObjectIdToObject(index.GetId(axe)), Is.EqualTo(AssetDatabase.LoadMainAssetAtPath(k_Weapons + "/Axe.asset")));

            ContentIndexColumn<WeaponCategory> category = index.GetColumn<WeaponCategory>("category");
            ContentIndexColumn<int> damage = index.GetColumn<int>("damage");
            ContentIndexSelection strongMelee = index.Where(category, c => c == WeaponCategory.Melee).Where(damage, d => d > 10);
            Assert.That(strongMelee.Select(entry => index.GetColumn<string>("weaponId")[entry]), Is.EqualTo(new[] { "axe" }));
            Assert.That(index.Where(category, damage, (c, d) => c == WeaponCategory.Melee || d < 9).Count, Is.EqualTo(3));
            Assert.That(() => index.GetColumn<string>("damage"), Throws.ArgumentException.With.Message.Contains("holds Int32 values"));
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
