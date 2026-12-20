using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>One content type entry on one line: the script, then how its assets are included.</summary>
    [CustomPropertyDrawer(typeof(ContentType))]
    internal sealed class ContentTypeDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var row = new VisualElement().WithClass("ct-content-type");
            var script = new ObjectField { objectType = typeof(MonoScript), allowSceneObjects = false }.WithClass("ct-content-type__script");
            script.BindProperty(property.FindPropertyRelative("m_Script"));
            script.tooltip = "The script of a runtime ScriptableObject type. Assets of derived types are included too.";
            row.Add(script);

            var mode = new EnumField().WithClass("ct-content-type__mode");
            mode.BindProperty(property.FindPropertyRelative("m_Mode"));
            mode.tooltip = "Root: every asset loads when its directory is registered. Indexed: assets load one at a time by key, through a generated index.";
            row.Add(mode);
            return row;
        }
    }
}
