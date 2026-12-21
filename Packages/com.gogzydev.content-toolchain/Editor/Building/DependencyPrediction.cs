using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Unity.Loading;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Build.Content;
using UnityEditor.Build.Player;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>
    /// Predicts which assets a content directory will contain before it's built, so assets that would ship in two
    /// directories are reported while they can still be moved. <c>AssetDatabase.GetDependencies</c> alone over- and
    /// under-reports (it misses <c>Loadable</c> targets and reports what never reaches a player), so the exact method
    /// asks the build's own dependency calls, with the player's compiled types, and follows Loadable and scene ids.
    /// </summary>
    /// <remarks>
    /// <c>ContentBuildInterface</c> is documented as meant for internal use. A check after code loads confirms it works;
    /// if it doesn't, or a call throws later, prediction falls back to <c>GetDependencies</c> and marks its results as
    /// approximate. The report after a build is exact either way.
    /// </remarks>
    internal static partial class DependencyPrediction
    {
        private static readonly Regex k_SceneId = new Regex(@"m_SceneGUID: ([0-9a-f]{32})", RegexOptions.Compiled);
        private static readonly Regex k_LoadableId = new Regex(@"loadable: 1, guid: ([0-9a-f]{32})", RegexOptions.Compiled);

        private static bool s_Exact = true;
        private static string s_FallbackReason;

        /// <summary>True while the exact method works; false after it failed, until code reloads.</summary>
        public static bool IsExact => s_Exact;

        /// <summary>Why prediction is approximate, or null.</summary>
        public static string FallbackReason => s_FallbackReason;

        [OnCodeLoaded]
        private static void OnCodeLoaded()
        {
            s_Exact = true;
            s_FallbackReason = null;
            EditorApplication.delayCall += CheckExactMethod;
        }

        [OnCodeUnloading]
        private static void OnCodeUnloading()
        {
            EditorApplication.delayCall -= CheckExactMethod;
        }

        private static void CheckExactMethod()
        {
            string probe = AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("t:MonoScript", new[] { "Packages/com.gogzydev.content-toolchain/Editor" }).FirstOrDefault() ?? string.Empty);
            if (string.IsNullOrEmpty(probe))
            {
                return;
            }

            try
            {
                BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
                ObjectIdentifier[] ids = ContentBuildInterface.GetPlayerObjectIdentifiersInAsset(AssetDatabase.GUIDFromAssetPath(probe), target);
                ContentBuildInterface.GetPlayerDependenciesForObjects(ids, target, null);
            }
            catch (Exception exception)
            {
                FallBack(exception);
            }
        }

        private static void FallBack(Exception exception)
        {
            s_Exact = false;
            s_FallbackReason = $"Unity's build dependency calls failed ({exception.GetType().Name}: {exception.Message}), so duplicates before a build are approximate: they may include assets a player never gets. The report after the build is exact.";
            Debug.LogWarning($"Content Toolchain: {s_FallbackReason}");
        }

        /// <summary>
        /// Compiles the player's scripts for <paramref name="target"/>, once per build run, so dependencies follow only the
        /// fields a player has. Null when compiling fails; prediction then counts editor-only fields too.
        /// </summary>
        public static TypeDB CompilePlayerTypes(BuildTarget target)
        {
            string folder = Path.Combine(Path.GetFullPath("Temp"), "ContentToolchainPlayerScripts");
            try
            {
                var settings = new ScriptCompilationSettings { target = target, group = BuildPipeline.GetBuildTargetGroup(target) };
                return PlayerBuildInterface.CompilePlayerScripts(settings, folder).typeDB;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Content Toolchain: compiling the player's scripts for duplicate prediction failed ({exception.Message}); assets referenced only by editor-only fields may be reported too.");
                return null;
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        /// <summary>
        /// Every asset a content directory with <paramref name="roots"/> is expected to contain, mapped to the root that
        /// first pulls it in. Scripts aren't included; they're never in a content directory.
        /// </summary>
        public static Dictionary<string, string> Predict(IReadOnlyList<string> roots, BuildTarget target, TypeDB playerTypes, ICollection<string> notes = null)
        {
            var found = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string root in roots)
            {
                List<string> wave = found.ContainsKey(root) ? new List<string>() : new List<string> { root };
                while (wave.Count > 0)
                {
                    foreach (string path in wave)
                    {
                        found[path] = root;
                    }

                    var next = new List<string>();
                    next.AddRange(Dependencies(wave, target, playerTypes));
                    foreach (string path in wave)
                    {
                        next.AddRange(LoadableTargets(path, notes));
                    }

                    wave = next.Where(p => !string.IsNullOrEmpty(p) && !found.ContainsKey(p)).Distinct().ToList();
                }
            }

            return found.Where(pair => IsContent(pair.Key) && !GeneratedIndexes.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        }

        /// <summary>True for paths that can be in a content directory: project and package assets, not code.</summary>
        public static bool IsContent(string path)
        {
            return !string.IsNullOrEmpty(path)
                && (path.StartsWith("Assets/", StringComparison.Ordinal) || path.StartsWith("Packages/", StringComparison.Ordinal))
                && !path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                && !path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                && !path.EndsWith(".asmdef", StringComparison.OrdinalIgnoreCase);
        }

        // Scenes go through GetDependencies for their direct references: the exact scene call takes ~20 s per scene (M1).
        private static IEnumerable<string> Dependencies(List<string> wave, BuildTarget target, TypeDB playerTypes)
        {
            var result = new List<string>();
            var assets = new List<string>();
            foreach (string path in wave)
            {
                if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                {
                    result.AddRange(AssetDatabase.GetDependencies(path, false).Where(p => p != path));
                }
                else
                {
                    assets.Add(path);
                }
            }

            if (assets.Count == 0)
            {
                return result;
            }

            if (s_Exact)
            {
                try
                {
                    ObjectIdentifier[] ids = assets.SelectMany(p => ContentBuildInterface.GetPlayerObjectIdentifiersInAsset(AssetDatabase.GUIDFromAssetPath(p), target)).ToArray();
                    if (ids.Length > 0)
                    {
                        result.AddRange(ContentBuildInterface.GetPlayerDependenciesForObjects(ids, target, playerTypes)
                            .Select(id => AssetDatabase.GUIDToAssetPath(id.guid))
                            .Where(p => !string.IsNullOrEmpty(p)));
                    }

                    return result;
                }
                catch (Exception exception)
                {
                    FallBack(exception);
                }
            }

            result.AddRange(AssetDatabase.GetDependencies(assets.ToArray(), true));
            return result;
        }

        // Loadable and LoadableSceneId values are stored as GUIDs, so no dependency call follows them.
        private static IEnumerable<string> LoadableTargets(string path, ICollection<string> notes)
        {
            if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
            {
                return SceneLoadableTargets(path, notes);
            }

            Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
            if (type == null || !(type == typeof(GameObject) || typeof(ScriptableObject).IsAssignableFrom(type)))
            {
                return Array.Empty<string>();
            }

            var targets = new List<string>();
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset == null)
                {
                    continue;
                }

                using var serialized = new SerializedObject(asset);
                SerializedProperty property = serialized.GetIterator();
                bool enter = true;
                while (property.Next(enter))
                {
                    enter = ShouldEnter(property);
                    if (property.propertyType == SerializedPropertyType.LoadableObjectId)
                    {
                        Object target = LoadableObjectIdEditorUtility.LoadableObjectIdToObject((LoadableObjectId)property.boxedValue);
                        if (target != null)
                        {
                            targets.Add(AssetDatabase.GetAssetPath(target));
                        }
                    }
                    else if (property.propertyType == SerializedPropertyType.LoadableSceneId)
                    {
                        targets.Add(AssetDatabase.GUIDToAssetPath(LoadableSceneIdEditorUtility.LoadableSceneIdToGuid((LoadableSceneId)property.boxedValue)));
                    }
                }
            }

            return targets;
        }

        // Walking every element of large plain arrays made the scan 15 times slower in M1.
        private static bool ShouldEnter(SerializedProperty property)
        {
            if (property.propertyType == SerializedPropertyType.String)
            {
                return false;
            }

            if (!property.isArray)
            {
                return true;
            }

            switch (property.arrayElementType)
            {
                case "int":
                case "float":
                case "double":
                case "bool":
                case "char":
                case "UInt8":
                case "SInt8":
                case "SInt16":
                case "UInt16":
                case "UInt32":
                case "SInt64":
                case "UInt64":
                case "string":
                    return false;
                default:
                    return true;
            }
        }

        // Reading the text avoids opening each scene; it needs scenes saved as text.
        private static IEnumerable<string> SceneLoadableTargets(string path, ICollection<string> notes)
        {
            string text = File.ReadAllText(path);
            if (!text.StartsWith("%YAML", StringComparison.Ordinal))
            {
                notes?.Add($"The scene '{path}' isn't saved as text, so its Loadable references weren't followed. Set Project Settings > Editor > Asset Serialization to Force Text.");
                return Array.Empty<string>();
            }

            return k_SceneId.Matches(text).Cast<Match>().Concat(k_LoadableId.Matches(text).Cast<Match>())
                .Select(match => AssetDatabase.GUIDToAssetPath(match.Groups[1].Value))
                .Where(p => !string.IsNullOrEmpty(p))
                .ToList();
        }
    }
}
