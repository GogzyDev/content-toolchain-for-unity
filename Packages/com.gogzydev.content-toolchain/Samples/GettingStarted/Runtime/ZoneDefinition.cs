using Unity.Loading;
using UnityEngine;

namespace ContentToolchain.Samples.GettingStarted
{
    /// <summary>
    /// A region of the Hollow the player can enter. The content profiles list zones as a <b>Root</b> type.
    /// </summary>
    /// <remarks>
    /// A scene can't be a root, so a zone refers to its scene by <see cref="LoadableSceneId"/>. The scene then ships in
    /// the same content directory as the zone, and isn't in the player's scene list: <see cref="ZoneScenes"/> loads it
    /// by id.
    /// </remarks>
    [CreateAssetMenu(menuName = "Lanternfall/Zone", order = 2)]
    public sealed class ZoneDefinition : ScriptableObject
    {
        [Tooltip("The name shown in the menu and in the zone.")]
        [SerializeField] private string m_DisplayName = "";

        [Tooltip("The text shown on the zone's card.")]
        [SerializeField, TextArea] private string m_Description = "";

        [Tooltip("The recommended player level, shown on the zone's card.")]
        [SerializeField, Range(1, 30)] private int m_RecommendedLevel = 1;

        [Tooltip("The scene loaded when the player enters.")]
        [SerializeField] private LoadableSceneId m_Scene;

        /// <summary>The name shown in the menu and in the zone.</summary>
        public string DisplayName => m_DisplayName;

        /// <summary>The text shown on the zone's card.</summary>
        public string Description => m_Description;

        /// <summary>The recommended player level.</summary>
        public int RecommendedLevel => m_RecommendedLevel;

        /// <summary>The scene loaded when the player enters.</summary>
        public LoadableSceneId Scene => m_Scene;
    }
}
