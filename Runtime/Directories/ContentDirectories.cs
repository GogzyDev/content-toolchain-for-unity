using System;
using System.Collections.Generic;
using System.IO;
using Unity.Loading;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// The content directories the game uses, and the startup that registers them. Directories shipped with a player
    /// and those found in the scan folders register at startup, before the first scene's <c>Awake</c> in Automatic mode;
    /// more can be registered at runtime (DLC installed later, patches, mods). Every registration is checked against the
    /// player, so a directory built for another player or Unity version is refused with a message instead of failing
    /// later. Loaders follow <see cref="Added"/> and <see cref="Removed"/> by themselves.
    /// </summary>
    /// <remarks>
    /// In editor Play mode with project content (the default, see Preferences &gt; Content Toolchain) nothing is
    /// registered: content comes straight from the project, startup is ready at once and <see cref="Register(string)"/> is
    /// ignored. Main thread only.
    /// </remarks>
    public static class ContentDirectories
    {
        private static readonly List<ContentDirectory> s_Registered = new List<ContentDirectory>();
        private static readonly List<string> s_Errors = new List<string>();
        private static ContentStartupPlan s_PendingPlan;
        private static ContentCompatibility.Expectation s_Expectation;
        private static bool s_HasExpectation;
        private static bool s_Ready;
        private static float s_Progress;
        private static bool s_ProjectContent;
        private static bool s_ToldAboutProjectContent;

        /// <summary>
        /// Raised before a directory is registered, once it's known to be a compatible content build, so the game can skip
        /// it: a mod the player turned off, a DLC they don't own, content built for another game version (see
        /// <see cref="ContentBuildInfo.Metadata"/>). Raised for startup's directories and the game's own registrations.
        /// </summary>
        /// <remarks>
        /// In Automatic startup, a player registers its directories before any scene loads, and before every
        /// <c>RuntimeInitializeOnLoadMethod</c> stage. To see them, subscribe in an <c>[OnCodeLoaded]</c> method, and
        /// unsubscribe in an <c>[OnCodeUnloading]</c> one.
        /// </remarks>
        public static event Action<DirectoryRegisteringEventArgs> Registering;

        /// <summary>Raised after a directory is registered.</summary>
        public static event Action<ContentDirectory> Added;

        /// <summary>
        /// Raised when a directory is being unregistered, after it leaves <see cref="Registered"/> and before Unity
        /// unregisters it, so loaders can release what they loaded from it.
        /// </summary>
        public static event Action<ContentDirectory> Removed;

        /// <summary>The registered directories, in registration order.</summary>
        public static IReadOnlyList<ContentDirectory> Registered => s_Registered;

        /// <summary>
        /// True once startup has registered what it could: the shipped directories, then the scan folders. Always true
        /// when Play mode uses project content.
        /// </summary>
        public static bool IsReady => s_Ready || s_ProjectContent;

        /// <summary>How far startup is, from 0 to 1.</summary>
        public static float Progress => IsReady ? 1f : s_Progress;

        /// <summary>What went wrong during startup: shipped directories that couldn't be registered.</summary>
        public static IReadOnlyList<string> Errors => s_Errors;

        /// <summary>True while startup waits for <see cref="StartAsync"/> (Manual startup mode).</summary>
        public static bool IsWaitingForStart => s_PendingPlan != null;

        /// <summary>True in editor Play mode when content comes straight from the project instead of built directories.</summary>
        public static bool UsesProjectContent => s_ProjectContent;

        /// <summary>
        /// Waits until startup is ready. Each call returns a new awaitable, so several callers can wait. In Manual mode it
        /// waits for <see cref="StartAsync"/>.
        /// </summary>
        public static async Awaitable WaitUntilReadyAsync()
        {
            while (!IsReady)
            {
                await Awaitable.NextFrameAsync();
            }
        }

        /// <summary>
        /// Runs startup in Manual mode: registers the shipped directories and the scan folders. Does nothing when startup
        /// already ran.
        /// </summary>
        public static async Awaitable StartAsync()
        {
            ContentStartupPlan plan = s_PendingPlan;
            s_PendingPlan = null;
            if (plan != null)
            {
                await RunAsync(plan);
            }

            await WaitUntilReadyAsync();
        }

        /// <summary>
        /// Registers the content directory in <paramref name="path"/>, a folder a content build wrote. Throws
        /// <see cref="ContentDirectoryException"/> when it isn't a content build, was built for another player, or its
        /// build name is already registered. Returns null, and registers nothing, when a <see cref="Registering"/> handler
        /// skipped it, and in editor Play mode with project content.
        /// </summary>
        public static ContentDirectory Register(string path)
        {
            return Register(path, ContentDirectorySource.Runtime, null, out _);
        }

        /// <summary>
        /// Registers every content directory directly inside <paramref name="folder"/>, in alphabetical order, and
        /// reports each one; a directory that fails doesn't stop the others. A missing folder registers nothing.
        /// </summary>
        public static List<ContentRegistration> RegisterAll(string folder)
        {
            return RegisterAll(folder, ContentDirectorySource.Runtime);
        }

        /// <summary>
        /// Unregisters <paramref name="directory"/>. Loaders release what they loaded from it; release your own
        /// <c>Loadable</c> references to its content first.
        /// </summary>
        public static void Unregister(ContentDirectory directory)
        {
            if (directory == null || !s_Registered.Remove(directory))
            {
                return;
            }

            try
            {
                Removed?.Invoke(directory);
            }
            finally
            {
                ContentLoadManager.UnregisterContentDirectory(directory.Handle);
            }
        }

        /// <summary>The registered directory with <paramref name="buildName"/>, or null.</summary>
        public static ContentDirectory Find(string buildName)
        {
            foreach (ContentDirectory directory in s_Registered)
            {
                if (string.Equals(directory.BuildName, buildName, StringComparison.OrdinalIgnoreCase))
                {
                    return directory;
                }
            }

            return null;
        }

        internal static ContentDirectory Register(string path, ContentDirectorySource source, ContentBuildInfo info, out string skipped)
        {
            skipped = null;
            if (s_ProjectContent)
            {
                if (!s_ToldAboutProjectContent)
                {
                    s_ToldAboutProjectContent = true;
                    Debug.Log($"Content Toolchain: Play mode uses project content, so registering '{path}' is ignored. To test registration, choose Built content in Preferences > Content Toolchain.");
                }

                return null;
            }

            if (!Application.isPlaying)
            {
                throw new ContentDirectoryException(path, "content directories can be registered only in Play mode or in a player.");
            }

            string fullPath = FullPath(path);
            info ??= ReadInfo(fullPath);
            if (!s_HasExpectation)
            {
                throw new ContentDirectoryException(path, "startup hasn't run, so the player's build target isn't known yet. Register directories from the first scene on, not from lifecycle callbacks.");
            }

            string problem = ContentCompatibility.Check(info, s_Expectation, out string warning);
            if (problem != null)
            {
                throw new ContentDirectoryException(path, problem);
            }

            ContentDirectory taken = Find(info.BuildName);
            if (taken != null)
            {
                throw new ContentDirectoryException(path, $"a directory named '{info.BuildName}' is already registered, from '{taken.Path}'. Build names must be unique; unregister the other one first, or give one profile another build name.");
            }

            skipped = RaiseRegistering(new DirectoryRegisteringEventArgs(fullPath, info, source));
            if (skipped != null)
            {
                return null;
            }

            ContentDirectoryHandle handle;
            try
            {
                handle = ContentLoadManager.RegisterContentDirectory(fullPath);
            }
            catch (Exception e)
            {
                throw new ContentDirectoryException(path, $"Unity refused it: {e.Message}", e);
            }

            if (warning != null)
            {
                Debug.LogWarning($"Content Toolchain: the content directory '{path}' was {warning}");
            }

            var directory = new ContentDirectory(fullPath, info, source, handle);
            s_Registered.Add(directory);
            Added?.Invoke(directory);
            return directory;
        }

        internal static List<ContentRegistration> RegisterAll(string folder, ContentDirectorySource source)
        {
            var results = new List<ContentRegistration>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                return results;
            }

            var candidates = new List<string>();
            foreach (string candidate in Directory.GetDirectories(folder))
            {
                if (File.Exists(System.IO.Path.Combine(candidate, ContentBuildInfo.FILE_NAME)))
                {
                    candidates.Add(candidate);
                }
            }

            candidates.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string candidate in candidates)
            {
                try
                {
                    ContentDirectory directory = Register(candidate, source, null, out string skipped);
                    results.Add(new ContentRegistration(candidate, directory, null, skipped));
                }
                catch (ContentDirectoryException e)
                {
                    results.Add(new ContentRegistration(candidate, null, e.Message, null));
                }
            }

            return results;
        }

        /// <summary>Starts with <paramref name="plan"/>: now in Automatic mode, at <see cref="StartAsync"/> in Manual mode.</summary>
        internal static void Begin(ContentStartupPlan plan)
        {
            Reset();
            s_Expectation = plan.Expectation;
            s_HasExpectation = true;
            foreach (string error in plan.Errors)
            {
                s_Errors.Add(error);
                Debug.LogError(error);
            }

            if (plan.Mode == ContentStartupMode.Manual)
            {
                s_PendingPlan = plan;
            }
            else
            {
                // Without downloads it never waits, so it finishes here, before the first scene's Awake.
                _ = RunAsync(plan);
            }
        }

        /// <summary>Editor Play mode with project content: nothing to register, ready at once.</summary>
        internal static void BeginProjectContent()
        {
            Reset();
            s_ProjectContent = true;
        }

        /// <summary>Unregisters everything and forgets startup, as when Play mode ends.</summary>
        internal static void Reset()
        {
            for (int i = s_Registered.Count - 1; i >= 0; i--)
            {
                Unregister(s_Registered[i]);
            }

            s_Errors.Clear();
            s_PendingPlan = null;
            s_HasExpectation = false;
            s_Ready = false;
            s_Progress = 0f;
            s_ProjectContent = false;
            s_ToldAboutProjectContent = false;
        }

        // A file path made absolute; a URL as it is: Android's shipped directories are inside the APK
        // (jar:file://…/base.apk!/assets/…), which GetFullPath would turn into a relative path.
        internal static string FullPath(string path)
        {
            return path.Contains("://") ? path : Path.GetFullPath(path);
        }

        private static async Awaitable RunAsync(ContentStartupPlan plan)
        {
            int total = plan.ShippedDirectories.Count + plan.ScanFolders.Count;
            int done = 0;
            foreach (ContentStartupPlan.Shipped shipped in plan.ShippedDirectories)
            {
                try
                {
                    if (shipped.Download != null)
                    {
                        long size = 0;
                        foreach (ContentRuntimeSettings.ShippedFile file in shipped.Download.Files)
                        {
                            size += file.size;
                        }

                        int before = done;
                        await ShippedDownload.FetchAsync(shipped.Download.Url, shipped.Path, shipped.Download.Files, shipped.Download.BuildInfoJson,
                            bytes => s_Progress = (before + (size > 0 ? bytes / (float)size : 1f)) / total);
                    }

                    Register(shipped.Path, ContentDirectorySource.Shipped, shipped.Info, out string skipped);
                    if (skipped != null)
                    {
                        Debug.Log($"Content Toolchain: the shipped content directory '{shipped.Path}' was skipped: {skipped}");
                    }
                }
                catch (ContentDirectoryException e)
                {
                    s_Errors.Add(e.Message);
                    Debug.LogError(e.Message);
                }
                catch (Exception e)
                {
                    // Such as storage full while downloading: report it and go on, so startup still becomes ready.
                    string message = $"Content Toolchain: can't register the shipped content directory '{shipped.Path}': {e.Message}";
                    s_Errors.Add(message);
                    Debug.LogError(message);
                }

                s_Progress = ++done / (float)total;
            }

            foreach (string folder in plan.ScanFolders)
            {
                foreach (ContentRegistration registration in RegisterAll(folder, ContentDirectorySource.Scanned))
                {
                    if (registration.SkipReason != null)
                    {
                        Debug.Log($"Content Toolchain: the content directory '{registration.Path}' was skipped: {registration.SkipReason}");
                    }
                    else if (!registration.Succeeded)
                    {
                        Debug.LogWarning(registration.Error + " It was skipped.");
                    }
                }

                s_Progress = ++done / (float)total;
            }

            s_Ready = true;
        }

        // The first handler's reason to skip, or null; a handler that throws is logged and the others still run.
        private static string RaiseRegistering(DirectoryRegisteringEventArgs args)
        {
            if (Registering == null)
            {
                return null;
            }

            foreach (Action<DirectoryRegisteringEventArgs> handler in Registering.GetInvocationList())
            {
                try
                {
                    handler(args);
                }
                catch (Exception exception)
                {
                    Debug.LogException(new Exception($"Content Toolchain: a Registering handler ({handler.Method.DeclaringType}.{handler.Method.Name}) failed.", exception));
                }
            }

            return args.SkipReason;
        }

        private static ContentBuildInfo ReadInfo(string path)
        {
            string file = System.IO.Path.Combine(path, ContentBuildInfo.FILE_NAME);
            if (!File.Exists(file))
            {
                throw new ContentDirectoryException(path, $"it isn't a content build: there's no {ContentBuildInfo.FILE_NAME} in it. Register the folder a content build wrote.");
            }

            ContentBuildInfo info = ContentBuildInfo.FromJson(File.ReadAllText(file));
            if (info == null)
            {
                throw new ContentDirectoryException(path, $"its {ContentBuildInfo.FILE_NAME} can't be read. Rebuild the directory.");
            }

            return info;
        }
    }
}
