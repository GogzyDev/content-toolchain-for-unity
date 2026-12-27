using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace ContentToolchain.Samples.Extending
{
    /// <summary>
    /// Stands in for a store: which festivals the player owns. A <see cref="ContentDirectories.Registering"/> handler
    /// skips the directory of any festival they don't own, reading the festival from the build's metadata, so nothing
    /// is loaded from it. The skipped ones are kept, so the menu can offer them and register them once bought.
    /// </summary>
    /// <remarks>
    /// The handler is added in <c>[OnCodeLoaded]</c>: in a player, startup registers the shipped directories and the
    /// scan folders before any scene loads, and before every <c>RuntimeInitializeOnLoadMethod</c> stage.
    /// </remarks>
    public static partial class FestivalOwnership
    {
        /// <summary>The metadata key the editor's <c>FestivalMetadata</c> writes.</summary>
        public const string METADATA_KEY = "festival";

        // A real game would ask its store. Harvest is owned from the start; Frostfall must be bought.
        private const string k_OwnedFromStart = "harvest";

        private static readonly HashSet<string> s_Owned = new HashSet<string> { k_OwnedFromStart };
        private static readonly Dictionary<string, string> s_Skipped = new Dictionary<string, string>();

        /// <summary>Festivals whose directory was skipped because they aren't owned, by id, with the directory's path.</summary>
        public static IReadOnlyDictionary<string, string> Skipped => s_Skipped;

        /// <summary>True when the player owns <paramref name="festival"/>.</summary>
        public static bool IsOwned(string festival)
        {
            return s_Owned.Contains(festival);
        }

        /// <summary>Buys <paramref name="festival"/> and registers its directory if it was skipped.</summary>
        public static ContentDirectory Buy(string festival)
        {
            s_Owned.Add(festival);
            if (!s_Skipped.Remove(festival, out string path))
            {
                return null;
            }

            try
            {
                return ContentDirectories.Register(path);
            }
            catch (ContentDirectoryException exception)
            {
                Debug.LogWarning($"Couldn't register the festival '{festival}': {exception.Message}");
                return null;
            }
        }

        [OnCodeLoaded]
        private static void OnCodeLoaded()
        {
            ContentDirectories.Registering += OnRegistering;
        }

        [OnCodeUnloading]
        private static void OnCodeUnloading()
        {
            ContentDirectories.Registering -= OnRegistering;
        }

        // Play mode keeps static state between sessions when domain reload is off, so a purchase made in one session is
        // forgotten when it ends, as a fresh player would forget it.
        [OnExitingPlayMode]
        private static void OnExitingPlayMode()
        {
            s_Owned.Clear();
            s_Owned.Add(k_OwnedFromStart);
            s_Skipped.Clear();
        }

        private static void OnRegistering(DirectoryRegisteringEventArgs args)
        {
            // Directories without the key aren't festivals: leave them alone.
            if (!args.Info.Metadata.TryGetValue(METADATA_KEY, out string festival) || IsOwned(festival))
            {
                return;
            }

            s_Skipped[festival] = args.Path;
            args.Skip($"the festival '{festival}' isn't owned");
        }
    }
}
