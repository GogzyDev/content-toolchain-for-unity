using System;
using System.Collections.Generic;

namespace ContentToolchain
{
    /// <summary>What a profile would ship, found by its discovery rules, with the reasons and the rules' problems.</summary>
    public sealed class DiscoveryResult
    {
        internal DiscoveryResult(ContentProfile profile, IReadOnlyList<DiscoveredAsset> assets,
            IReadOnlyList<DiscoveredAsset> excluded, IReadOnlyList<DiscoveryProblem> problems)
        {
            Profile = profile;
            Assets = assets;
            Excluded = excluded;
            Problems = problems;
        }

        /// <summary>The profile that was discovered.</summary>
        public ContentProfile Profile { get; }

        /// <summary>The assets the profile takes, sorted by path.</summary>
        public IReadOnlyList<DiscoveredAsset> Assets { get; }

        /// <summary>Assets an Include rule found but an Exclude rule left out, sorted by path.</summary>
        public IReadOnlyList<DiscoveredAsset> Excluded { get; }

        /// <summary>Problems the rules reported, and assets they added that couldn't be taken.</summary>
        public IReadOnlyList<DiscoveryProblem> Problems { get; }
    }

    /// <summary>One asset found by discovery: which content type it counts as, and why it was found.</summary>
    public sealed class DiscoveredAsset
    {
        internal DiscoveredAsset(string path, Type type, ContentType contentType, IReadOnlyList<string> reasons,
            IReadOnlyList<string> excludedBy)
        {
            Path = path;
            Type = type;
            ContentType = contentType;
            Reasons = reasons;
            ExcludedBy = excludedBy;
        }

        /// <summary>The asset's project path.</summary>
        public string Path { get; }

        /// <summary>The asset's own type (its main object's type).</summary>
        public Type Type { get; }

        /// <summary>The profile's entry the asset counts as: the most specific of its types that matches.</summary>
        public ContentType ContentType { get; }

        /// <summary>Why the Include rules found it, one line per rule, such as "Folders: in Assets/Content".</summary>
        public IReadOnlyList<string> Reasons { get; }

        /// <summary>Why the Exclude rules left it out; empty for assets the profile takes.</summary>
        public IReadOnlyList<string> ExcludedBy { get; }
    }

    /// <summary>A problem a discovery rule reported, or found with what it added.</summary>
    public readonly struct DiscoveryProblem
    {
        internal DiscoveryProblem(DiscoveryRule rule, CheckSeverity severity, string message)
        {
            Rule = rule;
            Severity = severity;
            Message = message;
        }

        /// <summary>The rule, or null for a rule entry whose class is missing.</summary>
        public DiscoveryRule Rule { get; }

        /// <summary>Whether it stops a build (an error) or only informs (a warning).</summary>
        public CheckSeverity Severity { get; }

        /// <summary>The message, starting with the rule's name.</summary>
        public string Message { get; }
    }
}
