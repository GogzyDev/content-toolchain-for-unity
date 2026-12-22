using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Networking;

namespace ContentToolchain
{
    /// <summary>
    /// Copies a content directory shipped with the player into local storage, file by file, where it can be registered.
    /// WebGL needs it: a directory can't be registered from a URL, and the player can't list its StreamingAssets, so the
    /// build lists each shipped directory's files. The build info is written last, so a complete copy is recognised and
    /// reused on the next visit, and an interrupted one is downloaded again.
    /// </summary>
    internal static class ShippedDownload
    {
        /// <summary>The folder under <c>Application.persistentDataPath</c> that holds the copies.</summary>
        internal const string FOLDER = "ContentToolchain";

        /// <summary>
        /// Downloads the directory at <paramref name="sourceUrl"/> into <paramref name="destination"/>, unless a
        /// complete copy of the same build is already there. <paramref name="progress"/> receives the bytes done so far.
        /// Throws <see cref="ContentDirectoryException"/> when a file can't be downloaded.
        /// </summary>
        internal static async Awaitable FetchAsync(string sourceUrl, string destination, IReadOnlyList<ContentRuntimeSettings.ShippedFile> files, string buildInfoJson, Action<long> progress = null)
        {
            if (IsComplete(destination, files, buildInfoJson))
            {
                return;
            }

            if (Directory.Exists(destination))
            {
                Directory.Delete(destination, true);
            }

            Directory.CreateDirectory(destination);
            long done = 0;
            foreach (ContentRuntimeSettings.ShippedFile file in files)
            {
                string url = sourceUrl.TrimEnd('/') + "/" + string.Join("/", Array.ConvertAll(file.path.Split('/'), Uri.EscapeDataString));
                using UnityWebRequest request = UnityWebRequest.Get(url);
                await request.SendWebRequest();
                byte[] data = request.result == UnityWebRequest.Result.Success ? request.downloadHandler.data : null;
                if (data == null || data.LongLength != file.size)
                {
                    string why = data == null ? request.error : $"it has {data.LongLength} bytes instead of {file.size}";
                    throw new ContentDirectoryException(destination, $"downloading '{url}' failed: {why}. Check that the player's StreamingAssets folder was uploaded with it.");
                }

                string target = Path.Combine(destination, file.path);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.WriteAllBytes(target, data);
                done += file.size;
                progress?.Invoke(done);
            }

            File.WriteAllText(Path.Combine(destination, ContentBuildInfo.FILE_NAME), buildInfoJson);
#if UNITY_WEBGL && !UNITY_EDITOR
            ContentToolchain_SyncFileSystem();
#endif
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        // Runtime/Plugins/WebGL/ContentToolchain.jslib: saves the copy to IndexedDB for the next visit.
        [DllImport("__Internal")]
        private static extern void ContentToolchain_SyncFileSystem();
#endif

        private static bool IsComplete(string destination, IReadOnlyList<ContentRuntimeSettings.ShippedFile> files, string buildInfoJson)
        {
            string info = Path.Combine(destination, ContentBuildInfo.FILE_NAME);
            if (!File.Exists(info) || File.ReadAllText(info) != buildInfoJson)
            {
                return false;
            }

            foreach (ContentRuntimeSettings.ShippedFile file in files)
            {
                var local = new FileInfo(Path.Combine(destination, file.path));
                if (!local.Exists || local.Length != file.size)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
