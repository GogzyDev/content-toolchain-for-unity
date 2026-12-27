using System.Collections.Generic;

namespace ContentToolchain
{
    /// <summary>
    /// Decides whether a content directory can be registered where the code runs. A directory built for another player
    /// fails in confusing ways (no roots, wrong shaders, silently corrupted data), so registration refuses it with a
    /// message saying why instead. In <see cref="ContentCompatibilityMode.Lenient"/> mode the mismatches that only may
    /// break loading become warnings; those that always break it are refused in both modes.
    /// </summary>
    internal static class ContentCompatibility
    {
        /// <summary>What the running player or editor accepts.</summary>
        public readonly struct Expectation
        {
            public Expectation(string buildTarget, string unityVersion, string layoutHash, bool isEditor, ContentCompatibilityMode mode)
            {
                BuildTarget = buildTarget;
                UnityVersion = unityVersion;
                LayoutHash = layoutHash;
                IsEditor = isEditor;
                Mode = mode;
            }

            public string BuildTarget { get; }

            public string UnityVersion { get; }

            public string LayoutHash { get; }

            public bool IsEditor { get; }

            public ContentCompatibilityMode Mode { get; }
        }

        /// <summary>
        /// Why <paramref name="info"/> must be refused, or null. <paramref name="warning"/> is set when it may be
        /// registered but might not load correctly (only in Lenient mode).
        /// </summary>
        public static string Check(ContentBuildInfo info, Expectation expected, out string warning)
        {
            warning = null;
            string built = $"(built by Content Toolchain {info.PackageVersion})";
            if (info.FormatVersion != ContentBuildInfo.CURRENT_FORMAT_VERSION)
            {
                return $"its build info has format version {info.FormatVersion}, and this version of Content Toolchain reads {ContentBuildInfo.CURRENT_FORMAT_VERSION} {built}. Rebuild it with the Content Toolchain version the game uses.";
            }

            if (info.BuildTarget != expected.BuildTarget)
            {
                string where = expected.IsEditor ? "the editor, which loads content built for" : "this player, built for";
                return $"it was built for {info.BuildTarget}, and {where} {expected.BuildTarget}. Build it for {expected.BuildTarget}.";
            }

            if (!info.WriteTypeTrees && expected.IsEditor)
            {
                return "it was built without type trees, which the editor can't load. Build it with Write Type Trees on to use it in Play mode.";
            }

            var risks = new List<string>();
            if (info.UnityVersion != expected.UnityVersion)
            {
                risks.Add($"it was built with Unity {info.UnityVersion}, and this {(expected.IsEditor ? "editor" : "player")} runs {expected.UnityVersion}. Rebuild it with Unity {expected.UnityVersion}.");
            }

            if (!info.WriteTypeTrees && (string.IsNullOrEmpty(info.LayoutHash) || info.LayoutHash != expected.LayoutHash))
            {
                risks.Add("it was built without type trees from scripts whose serialized fields differ from this player's, so its data would load corrupted. Rebuild it from the same scripts as the player, or with Write Type Trees on.");
            }

            if (risks.Count == 0)
            {
                return null;
            }

            if (expected.Mode == ContentCompatibilityMode.Lenient)
            {
                warning = "registered although it may not load correctly, because Content Compatibility is Lenient: " + string.Join(" Also, ", risks);
                return null;
            }

            return string.Join(" Also, ", risks) + " (Content Compatibility is Strict; Lenient registers it with a warning.)";
        }
    }
}
