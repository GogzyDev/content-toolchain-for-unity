using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ContentToolchain.Tests
{
    /// <summary>The batchmode arguments CI scripts depend on: picking profiles and refusing a wrong command line.</summary>
    internal sealed class CommandLineTests
    {
        // The fixtures have two saved profiles, Base and Dlc, in Assets/TestFixtures/Profiles.
        [TestCase(new string[0], int.MaxValue, null, TestName = "CommandLine_NoProfiles_UsesEveryProfile")]
        [TestCase(new[] { "-contentProfiles", "base", "-warningsAsErrors" }, 1, null, TestName = "CommandLine_ProfileByName_IsPicked")]
        [TestCase(new[] { "-contentProfiles", "Base", "dlc", "-quit" }, 2, null, TestName = "CommandLine_ProfilesAsSeparateArguments_AreAllPicked")]
        [TestCase(new[] { "-contentProfiles" }, -1, "needs a value", TestName = "CommandLine_ProfilesWithoutValue_IsRefused")]
        [TestCase(new[] { "-contentProfiles", "-quit" }, -1, "needs a value", TestName = "CommandLine_ProfilesFollowedByOption_IsRefused")]
        [TestCase(new[] { "-contentProfiles", "Base,Nope" }, -1, "no content profile is named 'Nope'", TestName = "CommandLine_UnknownProfile_IsRefused")]
        public void CommandLine_PicksProfiles(string[] args, int expectedProfiles, string expectedError)
        {
            if (expectedError != null)
            {
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(System.Text.RegularExpressions.Regex.Escape(expectedError)));
            }

            bool read = ContentBuildCommandLine.TryRead(args, out ContentBuildCommandLine.Arguments arguments);

            Assert.That(read, Is.EqualTo(expectedProfiles >= 0));
            if (read)
            {
                // int.MaxValue stands for every profile in the project, the samples' included.
                Assert.That(arguments.Profiles.Count, Is.EqualTo(expectedProfiles == int.MaxValue ? ContentProfiles.FindAll().Count : expectedProfiles));
            }
        }
    }
}
