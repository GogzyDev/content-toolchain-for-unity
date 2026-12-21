using Unity.Loading;
using UnityEngine;

namespace ContentToolchain.TestFixtures
{
    /// <summary>A level that references its scene by id, to test that a root's scene ships with it and loads by id.</summary>
    public class FixtureLevel : ScriptableObject
    {
        public LoadableSceneId scene;
    }
}
