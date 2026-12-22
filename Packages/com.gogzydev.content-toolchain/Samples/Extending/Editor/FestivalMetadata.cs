using Unity.Scripting.LifecycleManagement;
using UnityEditor;

namespace ContentToolchain.Samples.Extending
{
    /// <summary>
    /// Writes the festival's id into the content build's metadata while a festival profile builds. The metadata is
    /// saved in the directory's build info, which the game reads before registering it: <see cref="FestivalOwnership"/>
    /// skips a festival the player doesn't own without loading anything from it.
    /// </summary>
    internal static partial class FestivalMetadata
    {
        [OnCodeLoaded]
        private static void OnCodeLoaded()
        {
            ContentBuildEvents.ProfileBuilding += OnProfileBuilding;
        }

        [OnCodeUnloading]
        private static void OnCodeUnloading()
        {
            ContentBuildEvents.ProfileBuilding -= OnProfileBuilding;
        }

        private static void OnProfileBuilding(ProfileBuildingEventArgs args)
        {
            // FestivalPackCheck already made sure a festival profile has exactly one pack.
            foreach (string root in args.Roots)
            {
                if (AssetDatabase.GetMainAssetTypeAtPath(root) == typeof(FestivalPack))
                {
                    args.Metadata[FestivalOwnership.METADATA_KEY] = AssetDatabase.LoadAssetAtPath<FestivalPack>(root).Id;
                    return;
                }
            }
        }
    }
}
