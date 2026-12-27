using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Hooks into content builds: prepare or stop a build, change a profile's roots, and act on the result.
    /// Handlers run on the main thread, in the order they were added; one that throws is logged and the others still run.
    /// </summary>
    /// <example><code>
    /// [OnCodeLoaded]
    /// static void Hook() => ContentBuildEvents.ProfileBuilding += args =>
    /// {
    ///     if (args.Profile.BuildName == "Base")
    ///     {
    ///         args.Roots.RemoveAll(path => path.Contains("/WorkInProgress/"));
    ///     }
    ///
    ///     args.Metadata["gameVersion"] = Application.version;
    /// };
    /// </code></example>
    public static class ContentBuildEvents
    {
        /// <summary>
        /// Raised when a build starts, before checks run or anything is written, so a handler can prepare assets or stop it
        /// with <see cref="BuildStartingEventArgs.Fail"/>.
        /// </summary>
        public static event Action<BuildStartingEventArgs> BuildStarting;

        /// <summary>
        /// Raised for each profile after its rules found its roots and before duplicates are predicted, so a handler can add
        /// or remove roots. The build checks what's left: every root must be a main asset of a ScriptableObject type.
        /// </summary>
        public static event Action<ProfileBuildingEventArgs> ProfileBuilding;

        /// <summary>Raised when a build ends, whether it succeeded or not.</summary>
        public static event Action<ContentBuildResult> BuildFinished;

        internal static void RaiseBuildStarting(BuildStartingEventArgs args) => Raise(BuildStarting, args, nameof(BuildStarting));

        internal static void RaiseProfileBuilding(ProfileBuildingEventArgs args) => Raise(ProfileBuilding, args, nameof(ProfileBuilding));

        internal static void RaiseBuildFinished(ContentBuildResult result) => Raise(BuildFinished, result, nameof(BuildFinished));

        private static void Raise<T>(Action<T> handlers, T argument, string name)
        {
            if (handlers == null)
            {
                return;
            }

            foreach (Action<T> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(argument);
                }
                catch (Exception exception)
                {
                    Debug.LogException(new Exception($"Content Toolchain: a {name} handler ({handler.Method.DeclaringType}.{handler.Method.Name}) failed.", exception));
                }
            }
        }
    }

    /// <summary>The build about to start, and a way to stop it.</summary>
    public sealed class BuildStartingEventArgs
    {
        internal BuildStartingEventArgs(IReadOnlyList<ContentProfile> profiles, BuildTarget target)
        {
            Profiles = profiles;
            BuildTarget = target;
        }

        /// <summary>The profiles to build.</summary>
        public IReadOnlyList<ContentProfile> Profiles { get; }

        /// <summary>The target they're built for.</summary>
        public BuildTarget BuildTarget { get; }

        /// <summary>Why a handler stopped the build, or null.</summary>
        public string FailureMessage { get; private set; }

        /// <summary>Stops the build before anything is built; <paramref name="message"/> says why and is reported as an error.</summary>
        public void Fail(string message)
        {
            FailureMessage ??= string.IsNullOrWhiteSpace(message) ? "A BuildStarting handler stopped the build." : message;
        }
    }

    /// <summary>
    /// One profile about to be built: its roots, which a handler may change, metadata to record in the build, and a way
    /// to stop the build because of this profile.
    /// </summary>
    public sealed class ProfileBuildingEventArgs
    {
        internal ProfileBuildingEventArgs(ContentProfile profile, BuildTarget target, List<string> roots)
        {
            Profile = profile;
            BuildTarget = target;
            Roots = roots;
        }

        /// <summary>The profile being built.</summary>
        public ContentProfile Profile { get; }

        /// <summary>The target it's built for.</summary>
        public BuildTarget BuildTarget { get; }

        /// <summary>The asset paths of the roots, in build order. Add or remove paths to change what's built.</summary>
        public List<string> Roots { get; }

        /// <summary>
        /// Key/value strings saved with the build (in its build info), which a game reads at runtime from
        /// <see cref="ContentBuildInfo.Metadata"/>: a DLC's display name, the game version it needs, a mod's author.
        /// </summary>
        public Dictionary<string, string> Metadata { get; } = new Dictionary<string, string>();

        /// <summary>Why a handler stopped the build, or null.</summary>
        public string FailureMessage { get; private set; }

        /// <summary>
        /// Stops the build before anything is built, because of this profile; <paramref name="message"/> says why and is
        /// reported as an error for the profile.
        /// </summary>
        public void Fail(string message)
        {
            FailureMessage ??= string.IsNullOrWhiteSpace(message) ? "A ProfileBuilding handler stopped the build." : message;
        }
    }
}
