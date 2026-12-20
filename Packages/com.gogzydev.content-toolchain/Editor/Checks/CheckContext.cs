using System.Collections.Generic;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>How a check reports issues; the context of either kind of check.</summary>
    public abstract class CheckContext
    {
        private readonly List<CheckIssue> m_Issues;
        private readonly ContentProfile m_DefaultProfile;

        private protected CheckContext(List<CheckIssue> issues, ContentProfile defaultProfile)
        {
            m_Issues = issues;
            m_DefaultProfile = defaultProfile;
        }

        /// <summary>
        /// Reports a problem that stops a build. <paramref name="context"/> is the object to select when the issue is
        /// clicked; <paramref name="profile"/> the profile the issue belongs to (by default the checked profile).
        /// </summary>
        public void Error(string message, Object context = null, ContentProfile profile = null)
        {
            Report(CheckSeverity.Error, message, context, profile);
        }

        /// <summary>Reports a problem that doesn't stop a build. Parameters as for <see cref="Error"/>.</summary>
        public void Warning(string message, Object context = null, ContentProfile profile = null)
        {
            Report(CheckSeverity.Warning, message, context, profile);
        }

        private void Report(CheckSeverity severity, string message, Object context, ContentProfile profile)
        {
            profile ??= m_DefaultProfile;
            m_Issues.Add(new CheckIssue(severity, message, context != null ? context : profile, profile));
        }
    }

    /// <summary>What <see cref="ContentCheck.CheckProfile"/> checks: one profile and what it would ship.</summary>
    public sealed class ProfileCheckContext : CheckContext
    {
        internal ProfileCheckContext(DiscoveryResult discovery, List<CheckIssue> issues) : base(issues, discovery.Profile)
        {
            Discovery = discovery;
        }

        /// <summary>The profile.</summary>
        public ContentProfile Profile => Discovery.Profile;

        /// <summary>What the profile would ship.</summary>
        public DiscoveryResult Discovery { get; }
    }

    /// <summary>What <see cref="ContentCheck.CheckTogether"/> checks: profiles that ship together.</summary>
    public sealed class TogetherCheckContext : CheckContext
    {
        internal TogetherCheckContext(IReadOnlyList<DiscoveryResult> discoveries, List<CheckIssue> issues) : base(issues, null)
        {
            Discoveries = discoveries;
        }

        /// <summary>What each profile would ship, one entry per profile.</summary>
        public IReadOnlyList<DiscoveryResult> Discoveries { get; }
    }
}
