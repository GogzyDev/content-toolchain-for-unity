using System;

namespace ContentToolchain.TestFixtures
{
    /// <summary>
    /// An item's effect, stored by reference. Tests read it only through this base class, so the concrete types are
    /// referenced by content alone, as in a game whose effects are picked in the Inspector.
    /// </summary>
    [Serializable]
    public abstract class FixtureEffect
    {
        /// <summary>A description naming the concrete type and its data.</summary>
        public abstract string Describe();
    }

    /// <summary>An effect used only by content (Item_A); code never names it.</summary>
    [Serializable]
    public sealed class FixtureBurnEffect : FixtureEffect
    {
        public int damagePerSecond;

        public override string Describe()
        {
            return $"burn {damagePerSecond}";
        }
    }
}
