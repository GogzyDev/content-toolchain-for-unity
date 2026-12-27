using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// Any element with a field's label at its left, aligned with the other fields of an inspector (or not, on pages
    /// that set their own label width), for things that aren't fields themselves, such as a list. It holds no value.
    /// </summary>
    internal sealed class LabeledElement : BaseField<bool>
    {
        public LabeledElement(string label, VisualElement content, bool aligned = true) : base(label, content)
        {
            EnableInClassList(alignedFieldUssClassName, aligned);
            AddToClassList("ct-labeled");
            content.AddToClassList("ct-labeled__content");
        }
    }
}
