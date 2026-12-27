using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>One problem a content build found: a check issue, a failed profile, or an asset that ships twice.</summary>
    [Serializable]
    public sealed class ContentBuildProblem
    {
        [SerializeField] private CheckSeverity m_Severity;
        [SerializeField] private string m_Message;
        [SerializeField] private string m_ProfileName;
        [SerializeField] private string m_ProfileGuid;

        // For JsonUtility.
        private ContentBuildProblem()
        {
        }

        internal ContentBuildProblem(CheckSeverity severity, string message, string profileName, string profileGuid)
        {
            m_Severity = severity;
            m_Message = message;
            m_ProfileName = profileName;
            m_ProfileGuid = profileGuid;
        }

        /// <summary>Whether it stopped the build (an error) or not (a warning).</summary>
        public CheckSeverity Severity => m_Severity;

        /// <summary>What went wrong and how to fix it, without the profile's name (see <see cref="ToString"/>).</summary>
        public string Message => m_Message;

        /// <summary>The name of the profile it's about, or null for the build as a whole.</summary>
        public string ProfileName => string.IsNullOrEmpty(m_ProfileName) ? null : m_ProfileName;

        /// <summary>The profile it's about, or null for the build as a whole or when the profile was deleted since.</summary>
        public ContentProfile Profile => string.IsNullOrEmpty(m_ProfileGuid) ? null : AssetDatabase.LoadAssetAtPath<ContentProfile>(AssetDatabase.GUIDToAssetPath(m_ProfileGuid));

        /// <summary>The message with the profile's name, as logged.</summary>
        public override string ToString()
        {
            return ProfileName != null ? $"Content profile '{ProfileName}': {Message}" : Message;
        }
    }

    /// <summary>An asset that ships in more than one content directory, as separate copies.</summary>
    [Serializable]
    public sealed class ContentDuplicate
    {
        [SerializeField] private string m_AssetPath;
        [SerializeField] private List<string> m_BuildNames = new List<string>();
        [SerializeField] private List<string> m_PulledInBy = new List<string>();

        // For JsonUtility.
        private ContentDuplicate()
        {
        }

        internal ContentDuplicate(string assetPath)
        {
            m_AssetPath = assetPath;
        }

        /// <summary>The asset's path in the project.</summary>
        public string AssetPath => m_AssetPath;

        /// <summary>The build names of the content directories it ships in.</summary>
        public IReadOnlyList<string> BuildNames => m_BuildNames;

        /// <summary>
        /// For each of <see cref="BuildNames"/>, the root that pulls the asset in; null where it isn't known (a directory
        /// built earlier, or the report after a build).
        /// </summary>
        public IReadOnlyList<string> PulledInBy => m_PulledInBy.Select(p => string.IsNullOrEmpty(p) ? null : p).ToList();

        /// <summary>True for an asset from a package; render pipeline shaders, for example, ship with every directory that needs them.</summary>
        public bool IsPackageAsset => m_AssetPath.StartsWith("Packages/", StringComparison.Ordinal);

        internal void Add(string buildName, string pulledInBy)
        {
            m_BuildNames.Add(buildName);
            m_PulledInBy.Add(pulledInBy ?? string.Empty);
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            IEnumerable<string> places = m_BuildNames.Select((name, i) => string.IsNullOrEmpty(m_PulledInBy[i]) ? $"'{name}'" : $"'{name}' (through {Path.GetFileName(m_PulledInBy[i])})");
            return $"{m_AssetPath}: {string.Join(", ", places)}";
        }
    }

    /// <summary>What building one profile did: where it wrote, what it contains, and whether it worked.</summary>
    [Serializable]
    public sealed class ProfileBuildResult
    {
        [SerializeField] private string m_ProfileName;
        [SerializeField] private string m_ProfileGuid;
        [SerializeField] private string m_BuildName;
        [SerializeField] private string m_OutputFolder;
        [SerializeField] private bool m_Succeeded;
        [SerializeField] private string m_Message;
        [SerializeField] private List<string> m_Roots = new List<string>();
        [SerializeField] private List<string> m_Assets = new List<string>();
        [SerializeField] private List<string> m_Files = new List<string>();
        [SerializeField] private long m_Size;
        [SerializeField] private double m_Seconds;

        // For JsonUtility.
        private ProfileBuildResult()
        {
        }

        internal ProfileBuildResult(string profileName, string profileGuid, string buildName, string outputFolder)
        {
            m_ProfileName = profileName;
            m_ProfileGuid = profileGuid;
            m_BuildName = buildName;
            m_OutputFolder = outputFolder;
        }

        /// <summary>The profile's asset name.</summary>
        public string ProfileName => m_ProfileName;

        /// <summary>The profile, or null when it was deleted since.</summary>
        public ContentProfile Profile => AssetDatabase.LoadAssetAtPath<ContentProfile>(AssetDatabase.GUIDToAssetPath(m_ProfileGuid));

        /// <summary>The content directory's name.</summary>
        public string BuildName => m_BuildName;

        /// <summary>The content directory, absolute; null when the output path is empty.</summary>
        public string OutputFolder => m_OutputFolder;

        /// <summary>Whether the content directory was built and is in <see cref="OutputFolder"/>.</summary>
        public bool Succeeded => m_Succeeded;

        /// <summary>One line on the outcome; for a failure, why.</summary>
        public string Message => m_Message;

        /// <summary>The root assets it was built from, after the <see cref="ContentBuildEvents.ProfileBuilding"/> handlers.</summary>
        public IReadOnlyList<string> Roots => m_Roots;

        /// <summary>Every project and package asset in the directory, from Unity's build report.</summary>
        public IReadOnlyList<string> Assets => m_Assets;

        /// <summary>The files written, relative to <see cref="OutputFolder"/>.</summary>
        public IReadOnlyList<string> Files => m_Files;

        /// <summary>The total size of <see cref="Files"/>, in bytes.</summary>
        public long Size => m_Size;

        /// <summary>How long the build took.</summary>
        public TimeSpan Duration => TimeSpan.FromSeconds(m_Seconds);

        internal string ProfileGuid => m_ProfileGuid;

        internal List<string> EditableRoots => m_Roots;

        internal void Finish(bool succeeded, string message, IEnumerable<string> assets, IEnumerable<string> files, long size, TimeSpan duration)
        {
            m_Succeeded = succeeded;
            m_Message = message;
            m_Assets = assets?.ToList() ?? new List<string>();
            m_Files = files?.ToList() ?? new List<string>();
            m_Size = size;
            m_Seconds = duration.TotalSeconds;
        }
    }

    /// <summary>
    /// What a content build did: the profiles it built, the problems it found, and the assets that ship twice, before
    /// and after building. The last one is kept in <c>Library/</c> for the Build Report window and
    /// <see cref="ContentBuilder.LastResult"/>.
    /// </summary>
    [Serializable]
    public sealed class ContentBuildResult
    {
        internal static string LastResultPath { get; set; } = "Library/ContentToolchain/LastBuild.json";

        [SerializeField] private string m_BuildTarget;
        [SerializeField] private bool m_Succeeded;
        [SerializeField] private string m_Message;
        [SerializeField] private string m_FinishedAt;
        [SerializeField] private double m_Seconds;
        [SerializeField] private List<ProfileBuildResult> m_Profiles = new List<ProfileBuildResult>();
        [SerializeField] private List<ContentBuildProblem> m_Problems = new List<ContentBuildProblem>();
        [SerializeField] private bool m_PredictionExact;
        [SerializeField] private List<ContentDuplicate> m_PredictedDuplicates = new List<ContentDuplicate>();
        [SerializeField] private List<ContentDuplicate> m_Duplicates = new List<ContentDuplicate>();

        // For JsonUtility.
        private ContentBuildResult()
        {
        }

        internal ContentBuildResult(BuildTarget target)
        {
            m_BuildTarget = target.ToString();
        }

        /// <summary>The target the content was built for.</summary>
        public BuildTarget BuildTarget => Enum.TryParse(m_BuildTarget, out BuildTarget target) ? target : BuildTarget.NoTarget;

        /// <summary>True when every profile was built and no check found an error.</summary>
        public bool Succeeded => m_Succeeded;

        /// <summary>One line on the outcome.</summary>
        public string Message => m_Message;

        /// <summary>When the build ended, in UTC, like <see cref="ContentBuildInfo.BuiltAt"/>.</summary>
        public DateTime FinishedAt => DateTime.TryParse(m_FinishedAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime at) ? at : default;

        /// <summary>How long the whole build took.</summary>
        public TimeSpan Duration => TimeSpan.FromSeconds(m_Seconds);

        /// <summary>One result per profile that got as far as building, in build order.</summary>
        public IReadOnlyList<ProfileBuildResult> Profiles => m_Profiles;

        /// <summary>Every problem, in the order found: check issues, duplicates and failed profiles.</summary>
        public IReadOnlyList<ContentBuildProblem> Problems => m_Problems;

        /// <summary>How many problems are errors.</summary>
        public int Errors => m_Problems.Count(p => p.Severity == CheckSeverity.Error);

        /// <summary>How many problems are warnings.</summary>
        public int Warnings => m_Problems.Count(p => p.Severity == CheckSeverity.Warning);

        /// <summary>Assets predicted to ship twice before building, with the root that pulls each one in.</summary>
        public IReadOnlyList<ContentDuplicate> PredictedDuplicates => m_PredictedDuplicates;

        /// <summary>
        /// Whether <see cref="PredictedDuplicates"/> came from the build's own dependency calls (exact), rather than
        /// the approximate fallback.
        /// </summary>
        public bool PredictionExact => m_PredictionExact;

        /// <summary>Assets that ship twice according to the build reports: this build's directories and earlier builds of other profiles.</summary>
        public IReadOnlyList<ContentDuplicate> Duplicates => m_Duplicates;

        internal List<ProfileBuildResult> EditableProfiles => m_Profiles;

        internal void Problem(CheckSeverity severity, string message, ContentProfile profile = null)
        {
            string guid = profile != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(profile)) : null;
            m_Problems.Add(new ContentBuildProblem(severity, message, profile != null ? profile.name : null, guid));
        }

        internal void Problem(CheckSeverity severity, string message, string profileName, string profileGuid)
        {
            m_Problems.Add(new ContentBuildProblem(severity, message, profileName, profileGuid));
        }

        internal void SetPredicted(IEnumerable<ContentDuplicate> duplicates, bool exact)
        {
            m_PredictedDuplicates = duplicates.ToList();
            m_PredictionExact = exact;
        }

        internal void SetDuplicates(IEnumerable<ContentDuplicate> duplicates)
        {
            m_Duplicates = duplicates.ToList();
        }

        internal void Finish(string message, TimeSpan duration)
        {
            m_Succeeded = Errors == 0 && m_Profiles.All(p => p.Succeeded);
            m_Message = message;
            m_Seconds = duration.TotalSeconds;
            m_FinishedAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        }

        internal void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LastResultPath));
            File.WriteAllText(LastResultPath, JsonUtility.ToJson(this, true));
        }

        internal static ContentBuildResult Last()
        {
            try
            {
                return File.Exists(LastResultPath) ? JsonUtility.FromJson<ContentBuildResult>(File.ReadAllText(LastResultPath)) : null;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is IOException)
            {
                return null;
            }
        }
    }
}
