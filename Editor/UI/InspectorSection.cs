using UnityEditor;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// A foldout section drawn across the whole inspector like a component header, so a long inspector reads as a few
    /// named parts that can be folded away. Remembers whether it's open per section id, for every inspector that shows it.
    /// </summary>
    internal sealed class InspectorSection : Foldout
    {
        private const string k_PrefsPrefix = "ContentToolchain.Section.";

        private readonly Label m_Badge;

        public InspectorSection(string id, string title, string tooltip = null)
        {
            text = title;
            AddToClassList("ct-section");
            string key = k_PrefsPrefix + id;
            SetValueWithoutNotify(EditorPrefs.GetBool(key, true));

            var toggle = this.Q<Toggle>(className: toggleUssClassName);
            toggle.tooltip = tooltip;
            m_Badge = new Label().WithClass("ct-section__badge");
            toggle.Q(className: Toggle.inputUssClassName).Add(m_Badge);

            // Toggles inside the section send the same event type; only the section's own is its state.
            this.RegisterValueChangedCallback(evt =>
            {
                if (evt.target == this)
                {
                    EditorPrefs.SetBool(key, evt.newValue);
                }
            });
        }

        /// <summary>Short text at the right of the header, such as a count.</summary>
        public string Badge
        {
            set => m_Badge.text = value;
        }
    }
}
