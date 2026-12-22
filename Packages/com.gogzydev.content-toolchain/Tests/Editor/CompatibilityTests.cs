using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace ContentToolchain.Tests
{
    /// <summary>
    /// Which content directories a player or the editor accepts, in Strict and Lenient compatibility. The decision is
    /// plain logic, so it's tested here for targets this machine can't run (a Switch directory in a Linux player).
    /// </summary>
    internal sealed class CompatibilityTests
    {
        private const string k_Hash = "layout-1";

        private static IEnumerable<TestCaseData> Cases()
        {
            var player = new ContentCompatibility.Expectation("StandaloneLinux64", "6000.6.7f1", k_Hash, false, ContentCompatibilityMode.Strict);
            var editor = new ContentCompatibility.Expectation("StandaloneLinux64", "6000.6.7f1", k_Hash, true, ContentCompatibilityMode.Strict);
            var lenient = new ContentCompatibility.Expectation("StandaloneLinux64", "6000.6.7f1", k_Hash, false, ContentCompatibilityMode.Lenient);
            var lenientEditor = new ContentCompatibility.Expectation("StandaloneLinux64", "6000.6.7f1", k_Hash, true, ContentCompatibilityMode.Lenient);
            yield return new TestCaseData(Info("StandaloneLinux64", "6000.6.7f1", true, k_Hash), player, null).SetName("Compatibility_Matching_IsAccepted");
            yield return new TestCaseData(Info("Switch", "6000.6.7f1", true, k_Hash), player, "built for Switch, and this player, built for StandaloneLinux64").SetName("Compatibility_OtherTarget_IsRefused");
            yield return new TestCaseData(Info("StandaloneLinux64", "6000.6.6f1", true, k_Hash), player, "built with Unity 6000.6.6f1").SetName("Compatibility_OtherUnityVersion_IsRefused");
            yield return new TestCaseData(Info("StandaloneLinux64", "6000.6.7f1", false, k_Hash), player, null).SetName("Compatibility_NoTypeTreesSameLayout_IsAccepted");
            yield return new TestCaseData(Info("StandaloneLinux64", "6000.6.7f1", false, "layout-2"), player, "would load corrupted").SetName("Compatibility_NoTypeTreesOtherLayout_IsRefused");
            yield return new TestCaseData(Info("StandaloneLinux64", "6000.6.7f1", false, k_Hash), editor, "the editor can't load").SetName("Compatibility_NoTypeTreesInTheEditor_IsRefused");
            yield return new TestCaseData(Info("StandaloneLinux64", "6000.6.6f1", false, "layout-2"), lenient, "LENIENT: Unity 6000.6.6f1").SetName("Compatibility_Lenient_RegistersRisksWithAWarning");
            yield return new TestCaseData(Info("Switch", "6000.6.7f1", true, k_Hash), lenient, "built for Switch").SetName("Compatibility_Lenient_StillRefusesAnotherTarget");
            yield return new TestCaseData(Info("StandaloneLinux64", "6000.6.7f1", false, k_Hash), lenientEditor, "the editor can't load").SetName("Compatibility_Lenient_StillRefusesNoTypeTreesInTheEditor");
        }

        // problem: null when accepted, "LENIENT: text" when accepted with a warning containing text, otherwise the refusal.
        [TestCaseSource(nameof(Cases))]
        public void Compatibility_DecidesByTargetVersionAndLayout(ContentBuildInfo info, ContentCompatibility.Expectation expected, string problem)
        {
            string found = ContentCompatibility.Check(info, expected, out string warning);

            if (problem != null && problem.StartsWith("LENIENT: "))
            {
                Assert.That(found, Is.Null);
                Assert.That(warning, Does.Contain(problem.Substring(9)).And.Contain("corrupted").And.Contain("Lenient"));
            }
            else
            {
                Assert.That(found, problem == null ? Is.Null : Does.Contain(problem));
                Assert.That(warning, Is.Null);
            }
        }

        private static ContentBuildInfo Info(string target, string unityVersion, bool typeTrees, string layoutHash)
        {
            return new ContentBuildInfo("Dlc", target, unityVersion, "1.0.0", typeTrees, "LZ4Runtime", "guid", DateTime.UtcNow, layoutHash, null);
        }
    }
}
