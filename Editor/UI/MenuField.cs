using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// A field that looks like a popup but opens a menu built by its owner, for choices a plain popup can't show: several
    /// at once, or a searchable list. Its value is the text it shows.
    /// </summary>
    internal sealed class MenuField : BaseField<string>
    {
        private readonly TextElement m_Text;

        public MenuField(string label, Action<Rect> open, bool aligned = true) : base(label, new VisualElement())
        {
            AddToClassList("unity-base-popup-field");
            AddToClassList("unity-popup-field");
            EnableInClassList(alignedFieldUssClassName, aligned);
            AddToClassList("ct-menu-field");
            VisualElement input = this.Q(className: inputUssClassName);
            input.AddToClassList("unity-base-popup-field__input");
            input.AddToClassList("unity-popup-field__input");
            m_Text = new TextElement().WithClass("unity-base-popup-field__text");
            input.Add(m_Text);
            input.Add(new VisualElement().WithClass("unity-base-popup-field__arrow"));
            input.AddManipulator(new Clickable(() => open(input.worldBound)));
        }

        public override void SetValueWithoutNotify(string newValue)
        {
            base.SetValueWithoutNotify(newValue);
            m_Text.text = newValue;
        }
    }
}
