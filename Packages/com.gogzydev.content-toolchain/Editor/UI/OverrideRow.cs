using System;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// A setting that overrides a project setting, in one row like a Volume profile's: a checkbox at the left turns the
    /// override on, and the field beside it, showing the value that applies, can be edited only while it's on.
    /// </summary>
    internal sealed class OverrideRow : VisualElement
    {
        private readonly Toggle m_Toggle;
        private readonly VisualElement m_Field;

        public OverrideRow(VisualElement field, bool overridden, Action<bool> toggled)
        {
            AddToClassList("ct-override");
            m_Field = field;
            m_Toggle = new Toggle { value = overridden, tooltip = "Override the project setting for this player." }.WithClass("ct-override__toggle");
            m_Toggle.RegisterValueChangedCallback(change =>
            {
                if (change.target == m_Toggle)
                {
                    m_Field.SetEnabled(change.newValue);
                    toggled(change.newValue);
                }
            });
            field.AddToClassList("ct-override__field");
            field.SetEnabled(overridden);
            Add(m_Toggle);
            Add(field);
        }
    }
}
