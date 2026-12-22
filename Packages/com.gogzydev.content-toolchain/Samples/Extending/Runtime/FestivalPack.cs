using UnityEngine;

namespace ContentToolchain.Samples.Extending
{
    /// <summary>
    /// A festival: one per festival profile, a root. Its id goes into the content build's metadata, so the game can
    /// decide whether to register the directory before loading anything from it.
    /// </summary>
    [CreateAssetMenu(menuName = "Lanternfall Festivals/Festival Pack", fileName = "Festival Pack")]
    public sealed class FestivalPack : ScriptableObject, IFestivalContent
    {
        [Tooltip("The festival's id, such as 'harvest'. Lanterns name it in their Festival field.")]
        [SerializeField] private string m_Id;
        [SerializeField] private string m_DisplayName;
        [SerializeField, TextArea] private string m_Description;
        [SerializeField] private Color m_Color = Color.white;

        /// <summary>The festival's id.</summary>
        public string Id => m_Id;

        /// <summary>The name shown in the menu.</summary>
        public string DisplayName => m_DisplayName;

        /// <summary>One or two sentences shown in the menu.</summary>
        public string Description => m_Description;

        /// <summary>The festival's colour in the menu.</summary>
        public Color Color => m_Color;

        string IFestivalContent.Festival => m_Id;
    }
}
