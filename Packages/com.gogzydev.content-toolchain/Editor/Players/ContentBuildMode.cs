namespace ContentToolchain
{
    /// <summary>What a player build does with a content profile linked to its build profile.</summary>
    public enum ContentBuildMode
    {
        /// <summary>Build the content before the player and ship it inside the player.</summary>
        BuildAndInclude = 0,

        /// <summary>Build the content before the player but don't ship it (for example DLC uploaded separately).</summary>
        Build = 1,

        /// <summary>Ship the content's last build for the target inside the player, without building it again.</summary>
        Include = 2,
    }
}
