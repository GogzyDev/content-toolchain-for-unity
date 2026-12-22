using Unity.Scripting.LifecycleManagement;
using UnityEditor;

namespace ContentToolchain.Tests
{
    /// <summary>
    /// Stamps builds of the fixture profiles with metadata, so the runtime tests can read it from a registered directory
    /// and skip one by it, in Play mode and in test players alike (both build the fixtures through the same event).
    /// </summary>
    internal static partial class FixtureBuildMetadata
    {
        public const string KEY = "fixture";
        private const string k_Profiles = "Assets/TestFixtures/Profiles/";

        [OnCodeLoaded]
        private static void OnCodeLoaded()
        {
            ContentBuildEvents.ProfileBuilding += Stamp;
        }

        [OnCodeUnloading]
        private static void OnCodeUnloading()
        {
            ContentBuildEvents.ProfileBuilding -= Stamp;
        }

        private static void Stamp(ProfileBuildingEventArgs args)
        {
            if (AssetDatabase.GetAssetPath(args.Profile).StartsWith(k_Profiles, System.StringComparison.Ordinal))
            {
                args.Metadata[KEY] = args.Profile.BuildName;
            }
        }
    }
}
