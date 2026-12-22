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
    /// Built content in Play mode and in a player: startup registers the shipped Base directory and the separately built
    /// Dlc from a scan folder before the tests, the loaders find roots (with a managed reference code stripping must keep)
    /// and indexed content and follow the Dlc as it comes and goes (overriding a base key), a root's scene loads by id,
    /// and a directory built for another player is refused with a clear message. <c>BuiltFixtures</c>, in the editor
    /// tests, builds the fixtures before the run; a player test run ships them through its build profile's link.
    /// </summary>
    [PrebuildSetup("ContentToolchain.Tests.BuiltFixtures")]
    [PostBuildCleanup("ContentToolchain.Tests.BuiltFixtures")]
    internal sealed class BuiltContentTests
    {
        [UnitySetUp]
        public IEnumerator WaitForStartup()
        {
            while (!ContentDirectories.IsReady)
            {
                yield return null;
            }
        }

        // First, before other tests unregister and register the Dlc again.
        [Test, Order(0)]
        public void Startup_RegistersTheShippedAndScannedDirectories()
        {
            Assert.That(ContentDirectories.Errors, Is.Empty);
            Assert.That(ContentDirectories.UsesProjectContent, Is.False);
            Assert.That(ContentDirectories.Find("Base")?.Source, Is.EqualTo(ContentDirectorySource.Shipped));
            Assert.That(ContentDirectories.Find("Dlc")?.Source, Is.EqualTo(ContentDirectorySource.Scanned));
        }

        [Test]
        public void Loaders_FindContent_AndFollowTheDlcAsItComesAndGoes()
        {
            ContentDirectory dlc = ContentDirectories.Find("Dlc");
            Assert.That(dlc, Is.Not.Null);
            string dlcPath = dlc.Path;
            ContentDirectories.Unregister(dlc);
            try
            {
                using var items = new ContentLoader<FixtureItem>();
                using var weapons = new IndexedContentLoader<FixtureWeapon>();
                Assert.That(items.Roots.Select(r => r.name), Is.EqualTo(new[] { "Item_A", "Item_B" }));
                FixtureEffect effect = items.Roots.First().effect;
                Assert.That(effect?.GetType().Name, Is.EqualTo("FixtureBurnEffect"), "a type only content references survives code stripping");
                Assert.That(effect.Describe(), Is.EqualTo("burn 3"));
                Assert.That(weapons.Count, Is.EqualTo(3));
                Assert.That(weapons.Load("axe").damage, Is.EqualTo(12));
                Assert.That(weapons.Where<WeaponCategory, int>("category", "damage", (c, d) => c == WeaponCategory.Melee && d > 10).Select(e => e.GetValue<string>("weaponId")), Is.EqualTo(new[] { "axe" }));

                bool changed = false;
                items.Changed += () => changed = true;
                LogAssert.Expect(LogType.Warning, new Regex("the key 'axe' of FixtureWeapon is in both 'Base FixtureWeapon Index' and 'Dlc FixtureWeapon Index'"));
                dlc = ContentDirectories.Register(dlcPath);
                Assert.That(changed, Is.True);
                Assert.That(items.Roots.Select(r => r.name), Is.EqualTo(new[] { "Item_A", "Item_B", "Item_Dlc" }));
                Assert.That(weapons.Count, Is.EqualTo(3), "the Dlc's axe replaces the base one");
                Assert.That(weapons.Load("axe").damage, Is.EqualTo(20));

                ContentDirectories.Unregister(dlc);
                dlc = null;
                Assert.That(items.Roots.Select(r => r.name), Is.EqualTo(new[] { "Item_A", "Item_B" }));
                Assert.That(weapons.Load("axe").damage, Is.EqualTo(12));
            }
            finally
            {
                // Leave the Dlc registered, as startup did.
                if (ContentDirectories.Find("Dlc") == null)
                {
                    ContentDirectories.Register(dlcPath);
                }
            }
        }

        // Android's shipped directories are registered in place from inside the APK; a URL must reach Unity unchanged.
        [Test]
        public void DirectoryPaths_AreMadeAbsolute_ButUrlsAreKept()
        {
            const string APK = "jar:file:///data/app/game/base.apk!/assets/Content/Base";
            Assert.That(ContentDirectories.FullPath(APK), Is.EqualTo(APK));
            Assert.That(ContentDirectories.FullPath("/games/Game/DLC/../DLC/Pack").Replace('\\', '/'), Does.EndWith("/games/Game/DLC/Pack"));
        }

        // WebGL's startup downloads each shipped directory before registering it; file:// URLs take the same path here.
        [UnityTest]
        public IEnumerator ShippedDownload_CopiesADirectory_ThenReusesTheCompleteCopy()
        {
            string source = ContentDirectories.Find("Base").Path;
            var files = Directory.GetFiles(source, "*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(source, f).Replace('\\', '/'))
                .Where(f => f != ContentBuildInfo.FILE_NAME)
                .Select(f => new ContentRuntimeSettings.ShippedFile { path = f, size = new FileInfo(Path.Combine(source, f)).Length })
                .ToList();
            string json = File.ReadAllText(Path.Combine(source, ContentBuildInfo.FILE_NAME));
            string url = new System.Uri(source).AbsoluteUri;
            string copy = Path.Combine(Application.temporaryCachePath, "ShippedDownloadTest");
            try
            {
                yield return Wait(ShippedDownload.FetchAsync(url, copy, files, json));
                foreach (ContentRuntimeSettings.ShippedFile file in files)
                {
                    Assert.That(File.ReadAllBytes(Path.Combine(copy, file.path)), Is.EqualTo(File.ReadAllBytes(Path.Combine(source, file.path))), file.path);
                }

                Assert.That(File.ReadAllText(Path.Combine(copy, ContentBuildInfo.FILE_NAME)), Is.EqualTo(json));

                // Complete: kept as it is.
                string first = Path.Combine(copy, files[0].path);
                System.DateTime written = File.GetLastWriteTimeUtc(first);
                yield return Wait(ShippedDownload.FetchAsync(url, copy, files, json));
                Assert.That(File.GetLastWriteTimeUtc(first), Is.EqualTo(written));

                // Incomplete, as after an interrupted download: downloaded again.
                File.Delete(first);
                yield return Wait(ShippedDownload.FetchAsync(url, copy, files, json));
                Assert.That(File.Exists(first), Is.True);
            }
            finally
            {
                if (Directory.Exists(copy))
                {
                    Directory.Delete(copy, true);
                }
            }
        }

        private static IEnumerator Wait(Awaitable awaitable)
        {
            while (!awaitable.IsCompleted)
            {
                yield return null;
            }

            awaitable.GetAwaiter().GetResult();
        }

#if UNITY_EDITOR || DEBUG
        // The Loaded Content window reads only this snapshot, in Play mode and from development players.
        [UnityTest]
        public IEnumerator Snapshot_ShowsWhatEachLoaderHolds_UntilItsDisposed()
        {
            var weapons = new IndexedContentLoader<FixtureWeapon>();
            ContentIndexEntry entry = weapons.All.First(e => e.Index.name.StartsWith("Base"));
            string name = weapons.Load(entry).name;

            ContentSnapshot snapshot = ContentSnapshot.Take();
            ContentSnapshot.LoaderInfo loader = snapshot.loaders.Single(l => l.name == "IndexedContentLoader<FixtureWeapon>");
            Assert.That(loader.createdBy, Does.Contain(nameof(BuiltContentTests)));
            Assert.That(loader.loaded.Select(o => o.name), Is.EqualTo(new[] { name }));
            ContentSnapshot.DirectoryInfo baseDirectory = snapshot.directories.Single(d => d.buildName == "Base");
            Assert.That(baseDirectory.roots.Select(o => o.name), Has.Member("Item_A"));
            Assert.That(baseDirectory.loaded.Single(o => o.name == name).indexed, Is.True);
            Assert.That(baseDirectory.loaded.Select(o => o.name), Has.No.Member(nameof(FixtureWeapon)), "scripts stored with content are left out");

            weapons.Dispose();
            yield return null;
            yield return null;

            snapshot = ContentSnapshot.Take();
            Assert.That(snapshot.loaders.Select(l => l.name), Has.No.Member("IndexedContentLoader<FixtureWeapon>"));
            Assert.That(snapshot.directories.Single(d => d.buildName == "Base").loaded.Select(o => o.name), Has.No.Member(name));
        }
#endif

        // FixtureBuildMetadata, in the editor tests, stamps the fixture builds with their build names.
        [Test]
        public void RegisteringHandler_CanSkipADirectory_ByItsMetadata()
        {
            Assert.That(ContentDirectories.Find("Base").Info.Metadata["fixture"], Is.EqualTo("Base"), "a shipped directory keeps its metadata");
            ContentDirectory dlc = ContentDirectories.Find("Dlc");
            string dlcPath = dlc.Path;
            ContentDirectories.Unregister(dlc);
            void SkipDlc(DirectoryRegisteringEventArgs args)
            {
                if (args.Info.Metadata.TryGetValue("fixture", out string name) && name == "Dlc")
                {
                    args.Skip("not owned");
                }
            }

            ContentDirectories.Registering += SkipDlc;
            try
            {
                Assert.That(ContentDirectories.Register(dlcPath), Is.Null);
                ContentRegistration scanned = ContentDirectories.RegisterAll(Path.GetDirectoryName(dlcPath)).Single();
                Assert.That(scanned.SkipReason, Is.EqualTo("not owned"));
                Assert.That(scanned.Error, Is.Null);
                Assert.That(ContentDirectories.Find("Dlc"), Is.Null);
            }
            finally
            {
                ContentDirectories.Registering -= SkipDlc;
                ContentDirectories.Register(dlcPath);
            }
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
                int registered = ContentDirectories.Registered.Count;
                foreach (string file in Directory.GetFiles(ContentDirectories.Find("Dlc").Path))
                {
                    File.Copy(file, Path.Combine(copy, Path.GetFileName(file)), true);
                }

                string info = Path.Combine(copy, "ContentBuildInfo.json");
                File.WriteAllText(info, Regex.Replace(File.ReadAllText(info), "\"m_BuildTarget\": \"[^\"]*\"", "\"m_BuildTarget\": \"Switch\""));

                var refused = Assert.Throws<ContentDirectoryException>(() => ContentDirectories.Register(copy));
                Assert.That(refused.Message, Does.Contain("it was built for Switch").And.Contain("Build it for Standalone"));
                Assert.That(ContentDirectories.Registered.Count, Is.EqualTo(registered));
            }
            finally
            {
                Directory.Delete(copy, true);
            }
        }
    }
}
