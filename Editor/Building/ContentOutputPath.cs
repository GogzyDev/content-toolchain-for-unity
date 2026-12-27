using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Turns a profile's output path, with its tokens, into a folder. Output paths are relative to the project folder
    /// unless absolute, so the same profile builds to the same place on every machine.
    /// </summary>
    internal static class ContentOutputPath
    {
        public const string PLATFORM_TOKEN = "{Platform}";
        public const string NAME_TOKEN = "{Name}";
        public const string VERSION_TOKEN = "{Version}";
        public const string BUILD_PROFILE_TOKEN = "{BuildProfile}";
        public const string DEFAULT = "Builds/Content/" + PLATFORM_TOKEN + "/" + NAME_TOKEN;

        /// <summary>The absolute project folder, the parent of Assets.</summary>
        public static string ProjectFolder => Path.GetDirectoryName(Application.dataPath)?.Replace('\\', '/');

        /// <summary>The folder a profile builds to for <paramref name="target"/>, absolute; null when the path is empty.</summary>
        public static string Resolve(ContentProfile profile, BuildTarget target)
        {
            return Resolve(profile.OutputPath, target.ToString(), profile.BuildName, PlayerSettings.bundleVersion, ActiveBuildProfileName(target));
        }

        /// <summary>Replaces the tokens and makes the path absolute. Returns null for an empty template.</summary>
        public static string Resolve(string template, string platform, string buildName, string version, string buildProfile)
        {
            if (string.IsNullOrWhiteSpace(template))
            {
                return null;
            }

            string path = template.Trim()
                .Replace(PLATFORM_TOKEN, platform)
                .Replace(NAME_TOKEN, buildName)
                .Replace(VERSION_TOKEN, version)
                .Replace(BUILD_PROFILE_TOKEN, buildProfile)
                .Replace('\\', '/');
            return Path.GetFullPath(Path.Combine(ProjectFolder, path)).Replace('\\', '/').TrimEnd('/');
        }

        /// <summary>True when the folder is inside the project's Assets or Packages folder, where Unity would import the built files.</summary>
        public static bool IsImportedByUnity(string absolutePath)
        {
            string normalized = absolutePath.Replace('\\', '/').TrimEnd('/') + "/";
            string project = ProjectFolder + "/";
            return normalized.StartsWith(project + "Assets/", StringComparison.OrdinalIgnoreCase)
                || normalized.StartsWith(project + "Packages/", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The path relative to the project folder when it's inside it, for messages; otherwise as is.</summary>
        public static string ForDisplay(string absolutePath)
        {
            string project = ProjectFolder + "/";
            return absolutePath != null && absolutePath.StartsWith(project, StringComparison.Ordinal) ? absolutePath.Substring(project.Length) : absolutePath;
        }

        // M6 replaces this with the player build profile the content is built for.
        private static string ActiveBuildProfileName(BuildTarget target)
        {
            BuildProfile active = BuildProfile.GetActiveBuildProfile();
            return active != null ? active.name : target.ToString();
        }
    }
}
