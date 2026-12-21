using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ContentToolchain.TestFixtures;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ContentToolchain.Tests
{
    /// <summary>
    /// Built content in Play mode and in a player: startup registers the shipped Base directory before the tests, the
    /// loaders find roots and indexed content and follow a DLC registered at runtime (overriding a base key), a root's
    /// scene loads by id, and a directory built for another player is refused with a clear message.
    /// <c>BuiltFixtures</c>, in the editor tests, builds the fixtures before the run and removes them after.
    /// </summary>
    /// <remarks>The DLC registers straight from StreamingAssets, which works on desktop; Android and WebGL need other paths.</remarks>
    [PrebuildSetup("ContentToolchain.Tests.BuiltFixtures")]
    [PostBuildCleanup("ContentToolchain.Tests.BuiltFixtures")]
    internal sealed class BuiltContentTests
    {
        /// <summary>Where <c>BuiltFixtures</c> puts the Dlc directory, under StreamingAssets.</summary>
        public const string DLC_FOLDER = "ContentToolchainTests";

        private static string DlcPath => Path.Combine(Application.streamingAssetsPath, DLC_FOLDER, "Dlc");

        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            while (!ContentDirectories.IsReady)
            {
                yield return null;
            }
        }

        [Test]
        public void Startup_RegistersTheShippedDirectories()
        {
            Assert.That(ContentDirectories.Errors, Is.Empty);
            Assert.That(ContentDirectories.UsesProjectContent, Is.False);
            ContentDirectory shipped = ContentDirectories.Find("Base");
            Assert.That(shipped, Is.Not.Null);
            Assert.That(shipped.Source, Is.EqualTo(ContentDirectorySource.Shipped));
        }

        [Test]
        public void Loaders_FindContent_AndFollowADlcRegisteredAtRuntime()
        {
            using var items = new ContentLoader<FixtureItem>();
            using var weapons = new IndexedContentLoader<FixtureWeapon>();
            Assert.That(items.Roots.Select(r => r.name), Is.EqualTo(new[] { "Item_A", "Item_B" }));
            Assert.That(weapons.Count, Is.EqualTo(3));
            Assert.That(weapons.Load("axe").damage, Is.EqualTo(12));
            Assert.That(weapons.Where<WeaponCategory, int>("category", "damage", (c, d) => c == WeaponCategory.Melee && d > 10).Select(e => e.GetValue<string>("weaponId")), Is.EqualTo(new[] { "axe" }));

            bool changed = false;
            items.Changed += () => changed = true;
            LogAssert.Expect(LogType.Warning, new Regex("the key 'axe' of FixtureWeapon is in both 'Base FixtureWeapon Index' and 'Dlc FixtureWeapon Index'"));
            ContentDirectory dlc = ContentDirectories.Register(DlcPath);
            try
            {
                Assert.That(changed, Is.True);
                Assert.That(items.Roots.Select(r => r.name), Is.EqualTo(new[] { "Item_A", "Item_B", "Item_Dlc" }));
                Assert.That(weapons.Count, Is.EqualTo(3), "the Dlc's axe replaces the base one");
                Assert.That(weapons.Load("axe").damage, Is.EqualTo(20));
            }
            finally
            {
                ContentDirectories.Unregister(dlc);
            }

            Assert.That(items.Roots.Select(r => r.name), Is.EqualTo(new[] { "Item_A", "Item_B" }));
            Assert.That(weapons.Load("axe").damage, Is.EqualTo(12));
        }

        [UnityTest]
        public IEnumerator RootScene_LoadsById()
        {
            using var levels = new ContentLoader<FixtureLevel>();
            FixtureLevel level = levels.Roots.Single();

            yield return SceneManager.LoadSceneAsync(level.scene, new LoadSceneParameters(LoadSceneMode.Additive));

            Scene scene = SceneManager.GetSceneByLoadableSceneId(level.scene);
            Assert.That(scene.isLoaded, Is.True);
            Assert.That(scene.GetRootGameObjects().Select(g => g.name), Has.Member("FixtureLevelMarker"));
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        [Test]
        public void DirectoryBuiltForAnotherPlayer_IsRefusedWithAClearMessage()
        {
            string copy = Path.Combine(Application.temporaryCachePath, "ContentToolchainTests", "Elsewhere");
            Directory.CreateDirectory(copy);
            try
            {
                foreach (string file in Directory.GetFiles(DlcPath))
                {
                    File.Copy(file, Path.Combine(copy, Path.GetFileName(file)), true);
                }

                string info = Path.Combine(copy, "ContentBuildInfo.json");
                File.WriteAllText(info, Regex.Replace(File.ReadAllText(info), "\"m_BuildTarget\": \"[^\"]*\"", "\"m_BuildTarget\": \"Switch\""));

                var refused = Assert.Throws<ContentDirectoryException>(() => ContentDirectories.Register(copy));
                Assert.That(refused.Message, Does.Contain("it was built for Switch").And.Contain("Build it for Standalone"));
                Assert.That(ContentDirectories.Find("Dlc"), Is.Null);
            }
            finally
            {
                Directory.Delete(copy, true);
            }
        }
    }
}
