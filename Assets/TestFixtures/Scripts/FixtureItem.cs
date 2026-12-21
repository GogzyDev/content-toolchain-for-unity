using UnityEngine;

namespace ContentToolchain.TestFixtures
{
    /// <summary>An item, the base content type of the fixtures. Its icon lets two directories share an asset.</summary>
    public class FixtureItem : ScriptableObject
    {
        public string label;
        public Texture2D icon;
    }
}
