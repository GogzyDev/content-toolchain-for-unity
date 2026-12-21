using Unity.Loading;
using UnityEngine;

namespace ContentToolchain.TestFixtures
{
    /// <summary>
    /// A creature, unrelated to items, to test profiles with several content types. Its portrait is a Loadable, which
    /// a directory ships as a separately loadable object, and which plain dependency lookups don't follow.
    /// </summary>
    public class FixtureCreature : ScriptableObject
    {
        public string species;
        public Loadable<Texture2D> portrait;
    }
}
