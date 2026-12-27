using Unity.Loading;
using UnityEngine;

namespace ContentToolchain.Samples.GettingStarted
{
    /// <summary>
    /// Something the player can carry. The content profiles list items as a <b>Root</b> type: every item in a content
    /// directory loads with the directory, and <c>ContentLoader&lt;ItemDefinition&gt;</c> lists them.
    /// </summary>
    /// <remarks>
    /// The icon is a <see cref="Loadable{T}"/>, not a plain <see cref="Sprite"/> reference: it ships in the same content
    /// directory, but loads only when something asks for it, so a directory full of items doesn't keep every icon in
    /// memory. A plain reference would load the icon with the item.
    /// </remarks>
    [CreateAssetMenu(menuName = "Lanternfall/Item", order = 0)]
    public class ItemDefinition : ScriptableObject
    {
        /// <summary>The index column of <see cref="DisplayName"/>, for Indexed types derived from items.</summary>
        public const string DISPLAY_NAME_COLUMN = nameof(m_DisplayName);

        [Tooltip("The name shown in the menu.")]
        [ContentIndexValue] // Copied into the index of Indexed types derived from items, such as weapons.
        [SerializeField] private string m_DisplayName = "";

        [Tooltip("The text shown when the item is selected.")]
        [SerializeField, TextArea] private string m_Description = "";

        [Tooltip("Sets the colour of the name.")]
        [SerializeField] private ItemRarity m_Rarity = ItemRarity.Common;

        [Tooltip("The icon, loaded only when it's shown.")]
        [SerializeField] private Loadable<Sprite> m_Icon;

        /// <summary>The name shown in the menu.</summary>
        public string DisplayName => m_DisplayName;

        /// <summary>The text shown when the item is selected.</summary>
        public string Description => m_Description;

        /// <summary>How rare the item is.</summary>
        public ItemRarity Rarity => m_Rarity;

        /// <summary>The icon. Load it before use and release it when it's no longer shown.</summary>
        public Loadable<Sprite> Icon => m_Icon;
    }
}
