namespace ContentToolchain.Samples.Extending
{
    /// <summary>
    /// Content that belongs to a festival. <c>FestivalRule</c> reads it to put each asset in its festival's profile,
    /// whatever folder the asset is in.
    /// </summary>
    public interface IFestivalContent
    {
        /// <summary>The id of the festival, as its <see cref="FestivalPack.Id"/>.</summary>
        string Festival { get; }
    }
}
