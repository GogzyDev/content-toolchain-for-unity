using System.Linq;
using NUnit.Framework;

namespace ContentToolchain.Tests
{
    /// <summary>
    /// What the Unity CLI's <c>content</c> commands report, through the records they pass on (the commands themselves
    /// can only run against an editor): profile names resolve as on the command line, and profiles and their roots are
    /// described from the fixture profiles. The build record is covered with the fixture build in <see cref="BuildTests"/>.
    /// </summary>
    internal sealed class CommandTests
    {
        [TestCase(null, ContentCommandRecords.ResolveFailure.None, "Base,Dlc")]
        [TestCase("dlc, Base,DLC", ContentCommandRecords.ResolveFailure.None, "Dlc,Base")]
        [TestCase("Base,Nope", ContentCommandRecords.ResolveFailure.NotFound, "'Nope'")]
        public void ResolveProfiles_NamesProfilesAsTheCommandLineDoes(string names, ContentCommandRecords.ResolveFailure expected, string found)
        {
            ContentCommandRecords.ResolveFailure failure = ContentCommandRecords.ResolveProfiles(names, out var profiles, out string problem);

            Assert.That(failure, Is.EqualTo(expected));
            if (expected == ContentCommandRecords.ResolveFailure.None)
            {
                Assert.That(string.Join(",", profiles.Select(p => p.name)), Is.EqualTo(found));
            }
            else
            {
                Assert.That(problem, Does.Contain(found).And.Contain("Profiles: Base, Dlc"));
            }
        }

        [Test]
        public void Records_DescribeAProfile_AndWhatItBuilds()
        {
            ContentProfile fixtureBase = ContentProfiles.Find("Base");

            ContentCommandRecords.ProfileRecord profile = ContentCommandRecords.Profile(fixtureBase);
            ContentCommandRecords.ContentTypeRecord weapon = profile.contentTypes.Single(t => t.mode == "Indexed");
            Assert.That(weapon.key, Is.EqualTo("weaponId"), "the key from [ContentKey], as the inspector shows it");
            Assert.That(weapon.values, Is.EqualTo(new[] { "category", "damage" }));

            ContentCommandRecords.AssetRecord item = ContentCommandRecords.Assets(fixtureBase.Discover(), false).Single(a => a.path.EndsWith("/Item_A.asset"));
            Assert.That(item.contentType, Is.EqualTo("FixtureItem"));
            Assert.That(item.reasons, Is.Not.Empty);
        }
    }
}
