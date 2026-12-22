using UnityEditor.Build.Reporting;

namespace ContentToolchain
{
    /// <summary>
    /// What a player build with content produced: the content build that ran first and Unity's player build report.
    /// Scripts need both to tell a failed content build (no player built) from a failed player build.
    /// </summary>
    public sealed class ContentPlayerBuildResult
    {
        internal ContentPlayerBuildResult(ContentBuildResult content, BuildReport player, string problem = null)
        {
            Content = content;
            Player = player;
            Problem = problem;
        }

        /// <summary>The content build, or null when the player builds no content.</summary>
        public ContentBuildResult Content { get; }

        /// <summary>Unity's report of the player build, or null when it didn't start.</summary>
        public BuildReport Player { get; }

        /// <summary>Why the build didn't start, when it was refused before building anything; otherwise null.</summary>
        public string Problem { get; }

        /// <summary>True when the content (if any) and the player were built.</summary>
        public bool Succeeded => Problem == null && (Content == null || Content.Succeeded) && Player != null && Player.summary.result == BuildResult.Succeeded;
    }
}
