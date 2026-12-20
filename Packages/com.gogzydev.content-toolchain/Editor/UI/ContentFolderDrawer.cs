using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>A folder field: drag a folder from the Project window.</summary>
    [CustomPropertyDrawer(typeof(ContentFolder))]
    internal sealed class ContentFolderDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var field = new ObjectField { objectType = typeof(DefaultAsset), allowSceneObjects = false, tooltip = "A project folder." }.WithClass("ct-folder");
            field.BindProperty(property.FindPropertyRelative("m_Folder"));
            return field;
        }
    }
}
