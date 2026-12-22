using UnityEditor;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// Loads the package's stylesheets from Editor/Styles and names its icon folder, so UI code builds elements and names their classes while
    /// sizes, spacing and colours live in .uss files. Loaded by their Packages/ path, which works whether the package is
    /// embedded, installed from git or from a registry.
    /// </summary>
    internal static class PackageStyles
    {
        public const string PACKAGE_NAME = "com.gogzydev.content-toolchain";

        /// <summary>Where the package's icons are; Unity picks their d_ (dark skin) and @2x variants by name.</summary>
        public const string ICONS_FOLDER = "Packages/" + PACKAGE_NAME + "/Editor/Icons/";

        private const string k_StylesFolder = "Packages/" + PACKAGE_NAME + "/Editor/Styles/";

        /// <summary>Adds the named stylesheets (file names without .uss) to an element.</summary>
        public static void Add(VisualElement element, params string[] names)
        {
            foreach (string name in names)
            {
                var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(k_StylesFolder + name + ".uss");
                if (sheet != null)
                {
                    element.styleSheets.Add(sheet);
                }
            }
        }

        /// <summary>Adds a USS class and returns the element, so it can be built in one expression.</summary>
        public static T WithClass<T>(this T element, string className) where T : VisualElement
        {
            element.AddToClassList(className);
            return element;
        }
    }
}
