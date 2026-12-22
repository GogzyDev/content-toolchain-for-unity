using UnityEngine;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>How serious a check issue is.</summary>
    public enum CheckSeverity
    {
        /// <summary>Worth fixing; doesn't stop a build.</summary>
        Warning = 0,

        /// <summary>Stops a build.</summary>
        Error = 1,
    }

    /// <summary>One problem found by a check.</summary>
    public readonly struct CheckIssue
    {
        internal CheckIssue(CheckSeverity severity, string message, Object context, ContentProfile profile)
        {
            Severity = severity;
            Message = message;
            Context = context;
            Profile = profile;
        }

        /// <summary>Whether it stops a build (an error) or only informs (a warning).</summary>
        public CheckSeverity Severity { get; }

        /// <summary>What's wrong and how to fix it, without the profile's name (see <see cref="ToString"/>).</summary>
        public string Message { get; }

        /// <summary>The object to select for the issue, usually the profile.</summary>
        public Object Context { get; }

        /// <summary>The profile the issue belongs to, or null for an issue between profiles.</summary>
        public ContentProfile Profile { get; }

        /// <summary>The message with the profile's name, as logged.</summary>
        public override string ToString()
        {
            return Profile != null ? $"Content profile '{Profile.name}': {Message}" : Message;
        }

        /// <summary>Logs the issue as an error or a warning, with its context.</summary>
        public void Log()
        {
            if (Severity == CheckSeverity.Error)
            {
                Debug.LogError(ToString(), Context);
            }
            else
            {
                Debug.LogWarning(ToString(), Context);
            }
        }
    }
}
