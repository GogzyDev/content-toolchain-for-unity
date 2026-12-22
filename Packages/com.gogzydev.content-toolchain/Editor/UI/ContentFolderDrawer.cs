using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// A folder field that shows the folder's project path, not only its name, so folders with the same name in
    /// different places can be told apart. Unity's object picker lists folders by name too, so the field's button opens
    /// the system's folder dialog instead; dragging a folder from the Project window works as usual.
    /// </summary>
    [CustomPropertyDrawer(typeof(ContentFolder))]
    internal sealed class ContentFolderDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            SerializedProperty folderProperty = property.FindPropertyRelative("m_Folder");
            string path = folderProperty.propertyPath;
            SerializedObject owner = property.serializedObject;

            var row = new VisualElement().WithClass("ct-folder-field");
            var field = new ObjectField { objectType = typeof(DefaultAsset), allowSceneObjects = false, tooltip = "A project folder. Drag one from the Project window." }.WithClass("ct-folder");
            field.BindProperty(folderProperty);
            var label = new Label().WithClass("ct-folder__path");
            VisualElement display = field.Q(className: ObjectField.objectUssClassName);
            display.Add(label);
            row.Add(field);

            var browse = new Button(() => Browse(owner, path, field.value)) { tooltip = "Choose a folder." }.WithClass("ct-icon-button").WithClass("ct-folder__browse");
            browse.iconImage = Background.FromTexture2D((Texture2D)EditorGUIUtility.IconContent("Folder Icon").image);
            row.Add(browse);

            void Show(Object folder)
            {
                label.text = folder != null ? AssetDatabase.GetAssetPath(folder) : "None (Folder)";
                field.tooltip = folder != null ? label.text : "A project folder. Drag one from the Project window.";
            }

            field.RegisterValueChangedCallback(evt => Show(evt.newValue));
            field.TrackPropertyValue(folderProperty, changed => Show(changed.objectReferenceValue));
            Show(folderProperty.objectReferenceValue);
            return row;
        }

        private static void Browse(SerializedObject owner, string propertyPath, Object current)
        {
            string assetPath = FolderDialog.Choose(current != null ? AssetDatabase.GetAssetPath(current) : null);
            if (assetPath == null)
            {
                return;
            }

            owner.Update();
            owner.FindProperty(propertyPath).objectReferenceValue = AssetDatabase.LoadAssetAtPath<DefaultAsset>(assetPath);
            owner.ApplyModifiedProperties();
        }
    }
}
