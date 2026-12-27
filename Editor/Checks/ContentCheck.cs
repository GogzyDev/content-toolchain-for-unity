namespace ContentToolchain
{
    /// <summary>
    /// Base class for checks on content profiles, such as "every root has an id". The package's own checks catch setup
    /// mistakes; a project adds its own by deriving from this class, and every non-abstract check class in the project
    /// runs, before builds and in the profile inspector. Errors stop a build; warnings don't.
    /// </summary>
    /// <remarks>
    /// A check needs a parameterless constructor. A new instance runs each time, so a check keeps no state between runs.
    /// It only reads the project; it must not change assets. An exception thrown by a check is reported as an error.
    /// </remarks>
    public abstract class ContentCheck
    {
        /// <summary>Checks one profile and what it would ship. Does nothing by default.</summary>
        public virtual void CheckProfile(ProfileCheckContext context)
        {
        }

        /// <summary>
        /// Checks profiles that ship together, such as two profiles with the same build name. Does nothing by default.
        /// </summary>
        public virtual void CheckTogether(TogetherCheckContext context)
        {
        }
    }
}
