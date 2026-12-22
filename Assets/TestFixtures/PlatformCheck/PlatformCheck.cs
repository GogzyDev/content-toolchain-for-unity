using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ContentToolchain.TestFixtures;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace ContentToolchain.PlatformCheck
{
    /// <summary>
    /// A player that checks the platform rows of the development project's platform status on the device it runs on,
    /// with the test fixtures: startup, roots, loads, the index, a root's scene and a directory from a scan folder or
    /// local storage. It shows the result, logs it, writes it to <c>persistentDataPath/platform-check.txt</c>, posts it
    /// to <c>report</c> next to a WebGL page, and with <c>-quitAfterCheck</c> exits with 0 (passed) or 1 (failed), for
    /// headless runs. Development project only; it isn't part of the package.
    /// </summary>
    public sealed class PlatformCheck : MonoBehaviour
    {
        private readonly List<string> m_Lines = new List<string>();
        private int m_Passed;
        private int m_Failed;
        private bool m_Done;
        private Vector2 m_Scroll;
        private readonly List<string> m_Logged = new List<string>();

        private void Awake()
        {
            Application.logMessageReceived += OnLog;
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
        }

        // Errors and warnings the run logs, but the one the Dlc's axe is expected to cause.
        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (type != LogType.Log && !message.StartsWith("PLATFORM CHECK") && !message.Contains("the key 'axe' of FixtureWeapon")
                // Accepted noise: URP's post-processing shaders, stripped from builds that don't use them.
                && !message.Contains("Shader 'Hidden/Universal Render Pipeline/"))
            {
                m_Logged.Add($"{type}: {message}");
            }
        }

        private async void Start()
        {
            Line($"Platform {Application.platform}, {Backend()}, Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}");
            float started = Time.realtimeSinceStartup;
            await ContentDirectories.WaitUntilReadyAsync();
            Line("Startup ready in " + (Time.realtimeSinceStartup - started).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s");

            Check("3 startup registered the shipped Base directory", () =>
            {
                Expect(ContentDirectories.Errors.Count == 0, "startup errors: " + string.Join(" | ", ContentDirectories.Errors));
                ContentDirectory baseDirectory = ContentDirectories.Find("Base");
                Expect(baseDirectory?.Source == ContentDirectorySource.Shipped, "Base isn't registered as shipped");
                return baseDirectory.Path;
            });

            Check("4 roots load, with a managed reference stripping must keep", () =>
            {
                using var items = new ContentLoader<FixtureItem>();
                string[] names = items.Roots.Select(r => r.name).ToArray();
                Expect(names.Contains("Item_A") && names.Contains("Item_B"), "roots: " + string.Join(", ", names));
                FixtureEffect effect = items.Roots.First(r => r.name == "Item_A").effect;
                Expect(effect?.Describe() == "burn 3", "effect: " + (effect?.GetType().Name ?? "null"));
                return string.Join(", ", names);
            });

            Check("4, 5 the index finds by key and query; loads release", () =>
            {
                using var weapons = new IndexedContentLoader<FixtureWeapon>();
                Expect(weapons.TryFind("axe", out ContentIndexEntry axe), "no 'axe' in the index");
                int damage = weapons.Load(axe).damage;
                List<ContentIndexEntry> melee = weapons.Where<WeaponCategory>("category", c => c == WeaponCategory.Melee);
                Expect(melee.Count > 0, "the query found nothing");
                weapons.Release(axe);
                return $"{weapons.Count} weapons, axe damage {damage}, {melee.Count} melee";
            });

            await CheckAsync("6 a root's scene loads by id", async () =>
            {
                using var levels = new ContentLoader<FixtureLevel>();
                FixtureLevel level = levels.Roots.Single();
                await SceneManager.LoadSceneAsync(level.scene, new LoadSceneParameters(LoadSceneMode.Additive));
                Scene scene = SceneManager.GetSceneByLoadableSceneId(level.scene);
                Expect(scene.IsValid() && scene.GetRootGameObjects().Any(g => g.name == "FixtureLevelMarker"), "the scene or its marker is missing");
                string loaded = scene.name;
                await SceneManager.UnloadSceneAsync(scene);
                return loaded;
            });

            Check("7 a directory registers from a scan folder or local storage", () =>
            {
                ContentDirectory dlc = ContentDirectories.Find("Dlc");
#if UNITY_WEBGL && !UNITY_EDITOR
                // The browser has no folders to copy a DLC into; the downloaded Base copy is registered from local storage.
                if (dlc == null)
                {
                    string local = ContentDirectories.Find("Base").Path;
                    Expect(local.StartsWith(Application.persistentDataPath), "Base wasn't registered from local storage: " + local);
                    // The copy's files and when they were written show whether this visit downloaded them again.
                    string files = string.Join(", ", Directory.GetFiles(local).Select(f => $"{Path.GetFileName(f)} {new FileInfo(f).Length} B {File.GetLastWriteTimeUtc(f):HH:mm:ss}"));
                    return $"Base from {local} ({files})";
                }
#endif
                Expect(dlc != null, "no Dlc registered: copy it into a scan folder (" + Application.persistentDataPath + "/DLC or <game folder>/DLC)");
                using var weapons = new IndexedContentLoader<FixtureWeapon>();
                Expect(weapons.Load("axe").damage == 20, "the Dlc's axe doesn't override the base one");
                string path = dlc.Path;
                ContentDirectories.Unregister(dlc);
                Expect(weapons.Load("axe").damage == 12, "unregistering the Dlc didn't bring back the base axe");
                ContentDirectories.Register(path);
                return $"Dlc ({dlc.Source}) from {path}";
            });

            Check("the log has no errors or warnings", () =>
            {
                // Startup logs its errors before this component listens; they're in ContentDirectories.Errors.
                List<string> logged = ContentDirectories.Errors.Select(e => "Startup: " + e).Concat(m_Logged).ToList();
                Expect(logged.Count == 0, string.Join(" | ", logged));
                return "none";
            });

            m_Done = true;
            Line($"DONE passed={m_Passed} failed={m_Failed}");
            await Report();
            if (Environment.GetCommandLineArgs().Contains("-quitAfterCheck"))
            {
                Application.Quit(m_Failed == 0 ? 0 : 1);
            }
        }

        private void Check(string name, Func<string> check)
        {
            try
            {
                Pass(name, check());
            }
            catch (Exception e)
            {
                Fail(name, e);
            }
        }

        private async Awaitable CheckAsync(string name, Func<Awaitable<string>> check)
        {
            try
            {
                Pass(name, await check());
            }
            catch (Exception e)
            {
                Fail(name, e);
            }
        }

        private void Pass(string name, string detail)
        {
            m_Passed++;
            Line($"PASS {name}: {detail}");
        }

        private void Fail(string name, Exception e)
        {
            m_Failed++;
            Line($"FAIL {name}: {e.Message}");
        }

        private static void Expect(bool condition, string problem)
        {
            if (!condition)
            {
                throw new Exception(problem);
            }
        }

        private void Line(string line)
        {
            m_Lines.Add(line);
            Debug.Log("PLATFORM CHECK " + line);
        }

        private async Awaitable Report()
        {
            string text = string.Join("\n", m_Lines) + "\n";
            try
            {
                File.WriteAllText(Path.Combine(Application.persistentDataPath, "platform-check.txt"), text);
            }
            catch (Exception e)
            {
                Debug.LogWarning("PLATFORM CHECK couldn't write the report file: " + e.Message);
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            // The local test server stores it; on another server the request just fails.
            using UnityWebRequest request = new UnityWebRequest("report", "POST", new DownloadHandlerBuffer(), new UploadHandlerRaw(Encoding.UTF8.GetBytes(text)));
            await request.SendWebRequest();
#else
            await Awaitable.NextFrameAsync();
#endif
        }

        private static string Backend()
        {
#if ENABLE_IL2CPP
            return "IL2CPP";
#else
            return "Mono";
#endif
        }

        private void OnGUI()
        {
            float scale = Mathf.Max(1f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            var style = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            GUILayout.BeginArea(new Rect(20, 20, Screen.width / scale - 40, Screen.height / scale - 40));
            GUILayout.Label(m_Done ? (m_Failed == 0 ? "All checks passed" : $"{m_Failed} check(s) failed") : "Checking…", new GUIStyle(style) { fontSize = 24 });
            m_Scroll = GUILayout.BeginScrollView(m_Scroll);
            foreach (string line in m_Lines)
            {
                GUILayout.Label(line, style);
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
