using System;
using UnityEditor;

namespace ContentToolchain.Tests
{
    /// <summary>A project's own discovery rule, as a test assembly defines it: adds one asset by path.</summary>
    [Serializable]
    internal sealed class TestPathRule : DiscoveryRule
    {
        public string Path;

        public override string Description => "Adds one asset by path (Content Toolchain tests).";

        public override void Discover(DiscoveryContext context)
        {
            context.Add(Path, "named by the test");
        }
    }

    /// <summary>A rule that throws, to check that a broken rule becomes an error instead of breaking discovery.</summary>
    [Serializable]
    internal sealed class TestThrowingRule : DiscoveryRule
    {
        public override void Discover(DiscoveryContext context)
        {
            throw new InvalidOperationException("broken on purpose");
        }
    }

    /// <summary>
    /// A project's own check, as a test assembly defines it. Every check class runs on every profile, so it only
    /// reports while a test enables it.
    /// </summary>
    internal sealed class TestCheck : ContentCheck
    {
        public static bool Enabled;

        public override void CheckProfile(ProfileCheckContext context)
        {
            if (Enabled)
            {
                context.Warning($"test check saw {context.Discovery.Assets.Count} asset(s).");
            }
        }
    }

    /// <summary>Script lookups for the fixture types.</summary>
    internal static class TestScripts
    {
        public static MonoScript Of(Type type)
        {
            MonoScript script = ContentTypes.FindScript(type);
            if (script == null)
            {
                foreach (string guid in AssetDatabase.FindAssets(type.Name + " t:MonoScript"))
                {
                    var candidate = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid));
                    if (candidate != null && candidate.GetClass() == type)
                    {
                        return candidate;
                    }
                }
            }

            return script;
        }
    }
}
