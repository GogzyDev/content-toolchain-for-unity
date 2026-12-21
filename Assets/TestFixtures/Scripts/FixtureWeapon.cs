namespace ContentToolchain.TestFixtures
{
    /// <summary>What a fixture weapon is for, a baked index value queries filter on.</summary>
    public enum WeaponCategory
    {
        Melee = 0,
        Ranged = 1,
    }

    /// <summary>
    /// A weapon, derived from items, to test derived content types and indexes: its id is the key and its category a
    /// baked value, both by attribute; tests choose <c>damage</c> as a value through the profile.
    /// </summary>
    public class FixtureWeapon : FixtureItem
    {
        [ContentKey]
        public string weaponId;

        [ContentIndexValue]
        public WeaponCategory category;

        public int damage;
    }
}
