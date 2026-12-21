namespace ContentToolchain
{
    /// <summary>
    /// How strictly registration checks that a content directory fits the player. Strict suits released games; Lenient
    /// suits development, when rebuilding content for every test player costs more than the occasional broken load.
    /// </summary>
    public enum ContentCompatibilityMode
    {
        /// <summary>Refuse any directory that may not load correctly.</summary>
        Strict = 0,

        /// <summary>
        /// Register directories that only may not load correctly (built with another Unity version, or without type trees
        /// from scripts whose fields changed), with a warning. Directories that can't work are still refused.
        /// </summary>
        Lenient = 1,
    }
}
