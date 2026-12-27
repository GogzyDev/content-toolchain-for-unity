using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Assembly = System.Reflection.Assembly;
using System.Text;
using UnityEditor.Compilation;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// A hash of the serialized layout (field names and types) of every type the project's player assemblies serialize.
    /// A directory built without type trees loads correctly only into a player whose types have the same layout, so the
    /// content build and the player build both record it, and registration compares them. Any change in a runtime
    /// type's fields changes it, which is stricter than needed but never lets corrupted data through.
    /// </summary>
    internal static class ContentLayoutHash
    {
        private static string s_Cached;

        /// <summary>The hash for the code as compiled now; recomputed after each script compilation.</summary>
        public static string Compute()
        {
            if (s_Cached != null)
            {
                return s_Cached;
            }

            var names = new HashSet<string>(CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies).Select(a => a.name));
            var layout = new StringBuilder();
            foreach (Assembly assembly in UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies().Where(a => names.Contains(a.GetName().Name)).OrderBy(a => a.GetName().Name, StringComparer.Ordinal))
            {
                foreach (Type type in Types(assembly).Where(IsSerialized).OrderBy(t => t.FullName, StringComparer.Ordinal))
                {
                    layout.Append(type.FullName).Append('{');
                    foreach (FieldInfo field in SerializedFields(type))
                    {
                        layout.Append(field.Name).Append(':').Append(field.FieldType.FullName).Append(';');
                    }

                    layout.Append('}');
                }
            }

            s_Cached = Hash128.Compute(layout.ToString()).ToString();
            return s_Cached;
        }

        /// <summary>Forgets the hash, so the next call recomputes it. Scripts recompiling reload this class anyway.</summary>
        internal static void Clear()
        {
            s_Cached = null;
        }

        private static IEnumerable<Type> Types(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException e)
            {
                return e.Types.Where(t => t != null);
            }
        }

        private static bool IsSerialized(Type type)
        {
            return !type.IsGenericTypeDefinition && (typeof(ScriptableObject).IsAssignableFrom(type) || typeof(MonoBehaviour).IsAssignableFrom(type)
                || (type.IsValueType || type.IsClass) && type.IsDefined(typeof(SerializableAttribute), false) && !type.IsEnum && !typeof(Delegate).IsAssignableFrom(type));
        }

        private static IEnumerable<FieldInfo> SerializedFields(Type type)
        {
            return type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(f => !f.IsNotSerialized && !f.IsInitOnly && (f.IsPublic || f.IsDefined(typeof(SerializeField), true) || f.IsDefined(typeof(SerializeReference), true)))
                .OrderBy(f => f.DeclaringType?.FullName, StringComparer.Ordinal).ThenBy(f => f.Name, StringComparer.Ordinal);
        }
    }
}
