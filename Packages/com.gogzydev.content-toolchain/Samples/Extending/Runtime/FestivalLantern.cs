using UnityEngine;

namespace ContentToolchain.Samples.Extending
{
    /// <summary>
    /// A lantern the player can light, an indexed type: the menu lists every lantern from the index and loads only the
    /// ones that are lit, through <see cref="LimitedLanternLoader"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Lanternfall Festivals/Lantern", fileName = "Lantern")]
    public sealed class FestivalLantern : ScriptableObject, IFestivalContent
    {
        /// <summary>The index column of the name, for listing lanterns without loading them.</summary>
        public const string DISPLAY_NAME_COLUMN = nameof(m_DisplayName);

        [ContentKey]
        [SerializeField] private string m_Id;
        [ContentIndexValue]
        [SerializeField] private string m_DisplayName;
        [Tooltip("The id of the festival this lantern belongs to.")]
        [SerializeField] private string m_Festival;
        [SerializeField] private Color m_Light = Color.white;
        [SerializeField, TextArea] private string m_Description;

        /// <summary>The lantern's key in the index.</summary>
        public string Id => m_Id;

        /// <summary>The name shown in the menu.</summary>
        public string DisplayName => m_DisplayName;

        /// <summary>The colour of its light.</summary>
        public Color Light => m_Light;

        /// <summary>A sentence shown when it's lit.</summary>
        public string Description => m_Description;

        /// <inheritdoc/>
        public string Festival => m_Festival;
    }
}
