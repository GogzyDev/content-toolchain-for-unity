using UnityEngine;

namespace ContentToolchain.TestFixtures
{
    /// <summary>
    /// An item, the base content type of the fixtures. Its icon lets two directories share an asset; its effect is a
    /// managed reference whose concrete type only the data names, to check code stripping keeps it.
    /// </summary>
    public class FixtureItem : ScriptableObject
    {
        public string label;
        public Texture2D icon;
        [SerializeReference] public FixtureEffect effect;
    }
}
