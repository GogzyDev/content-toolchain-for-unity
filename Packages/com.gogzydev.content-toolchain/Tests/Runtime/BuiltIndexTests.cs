using System.IO;
using System.Linq;
using ContentToolchain.TestFixtures;
using NUnit.Framework;
using Unity.Loading;
using UnityEngine;
using UnityEngine.TestTools;

namespace ContentToolchain.Tests
{
    /// <summary>
    /// A built content index, registered from StreamingAssets, in Play mode and in a player: it finds an asset by key,
    /// loads it, and answers a query over baked values with the same results as the editor's in-memory index
    /// (<c>ContentToolchain.Tests.IndexTests</c> in the editor tests). <c>BuiltFixtures</c>, in the editor tests, builds
    /// the fixtures into StreamingAssets before the run and removes them after.
    /// </summary>
    /// <remarks>Registering straight from StreamingAssets works on desktop; Android and WebGL need M5's catalog.</remarks>
    [PrebuildSetup("ContentToolchain.Tests.BuiltFixtures")]
    [PostBuildCleanup("ContentToolchain.Tests.BuiltFixtures")]
    internal sealed class BuiltIndexTests
    {
        /// <summary>Where <c>BuiltFixtures</c> puts the fixture directories, under StreamingAssets.</summary>
        public const string FOLDER = "ContentToolchainTests";

        [Test]
        public void BuiltIndex_FindsByKeyLoadsAndAnswersQueries()
        {
            ContentDirectoryHandle directory = ContentLoadManager.RegisterContentDirectory(Path.Combine(Application.streamingAssetsPath, FOLDER, "Base"));
            try
            {
                ContentIndex index = ContentLoadManager.GetRootAssets(directory).OfType<ContentIndex>().Single(i => i.ContentType == typeof(FixtureWeapon));

                Assert.That(index.Count, Is.EqualTo(3));
                Assert.That(index.Columns.Select(c => c.Name), Is.EqualTo(new[] { "weaponId", "category", "damage" }));
                Assert.That(index.TryFind("axe", out int axe), Is.True);
                Assert.That(index.TryFind("spear", out _), Is.False);

                var loadable = new Loadable<FixtureWeapon>(index.GetId(axe));
                FixtureWeapon weapon = loadable.Load();
                Assert.That(weapon.weaponId, Is.EqualTo("axe"));
                Assert.That(weapon.damage, Is.EqualTo(12));
                loadable.Release();

                ContentIndexColumn<WeaponCategory> category = index.GetColumn<WeaponCategory>("category");
                ContentIndexColumn<int> damage = index.GetColumn<int>("damage");
                ContentIndexSelection strongMelee = index.Where(category, c => c == WeaponCategory.Melee).Where(damage, d => d > 10);
                Assert.That(strongMelee.Select(entry => index.GetColumn<string>("weaponId")[entry]), Is.EqualTo(new[] { "axe" }));
                Assert.That(index.Where(category, damage, (c, d) => c == WeaponCategory.Melee || d < 9).Count, Is.EqualTo(3));
            }
            finally
            {
                ContentLoadManager.UnregisterContentDirectory(directory);
            }
        }
    }
}
