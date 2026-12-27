namespace ContentToolchain
{
    /// <summary>When the content directories shipped with a player, and those in the scan folders, are registered.</summary>
    public enum ContentStartupMode
    {
        /// <summary>As early as possible, before the first scene's <c>Awake</c>.</summary>
        Automatic = 0,

        /// <summary>
        /// When the game calls <see cref="ContentDirectories.StartAsync"/>, for example after a splash, download or consent
        /// screen.
        /// </summary>
        Manual = 1,
    }
}
