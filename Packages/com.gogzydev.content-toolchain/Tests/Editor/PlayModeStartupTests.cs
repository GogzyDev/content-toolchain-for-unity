using NUnit.Framework;

namespace ContentToolchain.Tests
{
    /// <summary>
    /// What Play mode registers when the user chooses built content. A regression test: SessionState returns "" for a
    /// missing key, which read as an empty test override, so Play mode registered nothing while every test (which sets
    /// the override) passed.
    /// </summary>
    internal sealed class PlayModeStartupTests
    {
        [Test]
        public void Plan_BuiltContentWithoutOverride_UsesTheChosenProfiles()
        {
            PlayModeContentSettings settings = PlayModeContentSettings.instance;
            PlayModeContentSource source = settings.Source;
            PlayModeStartup.ClearOverride();
            try
            {
                settings.Source = PlayModeContentSource.BuiltContent;

                ContentStartupPlan plan = PlayModeStartup.Plan();

                // Each profile is either registered or reported as not built, depending on what this machine built.
                Assert.That(plan.ShippedDirectories.Count + plan.Errors.Count, Is.EqualTo(settings.Profiles().Count).And.GreaterThan(0));
            }
            finally
            {
                settings.Source = source;
            }
        }
    }
}
