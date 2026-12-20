using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Which types can be content: ScriptableObject types declared in runtime scripts, because a player can't load
    /// editor-only types and a content directory build only takes assets. Cached until scripts reload.
    /// </summary>
    internal static class ContentTypes
    {
        private static Dictionary<Type, MonoScript> s_ScriptsByType;
        private static List<Type> s_Candidates;

        /// <summary>Every type that can be content, sorted by full name.</summary>
        public static IReadOnlyList<Type> Candidates
        {
            get
            {
                EnsureCache();
                return s_Candidates;
            }
        }

        /// <summary>The runtime script that declares <paramref name="type"/>, or null.</summary>
        public static MonoScript FindScript(Type type)
        {
            EnsureCache();
            return type != null && s_ScriptsByType.TryGetValue(type, out MonoScript script) ? script : null;
        }

        /// <summary>Whether <paramref name="type"/> can be content; <paramref name="reason"/> says why not.</summary>
        public static bool IsValid(Type type, out string reason)
        {
            if (type == null)
            {
                reason = "the script doesn't declare a class (it's missing, or the project has compile errors).";
                return false;
            }

            if (!typeof(ScriptableObject).IsAssignableFrom(type))
            {
                reason = $"{type.Name} isn't a ScriptableObject; only ScriptableObject assets can be content.";
                return false;
            }

            if (type.ContainsGenericParameters)
            {
                reason = $"{type.Name} is an open generic type; pick a concrete type.";
                return false;
            }

            EnsureCache();
            if (!s_ScriptsByType.ContainsKey(type))
            {
                reason = $"{type.Name} is editor-only, so a player can't load it. Move it to a runtime assembly.";
                return false;
            }

            reason = null;
            return true;
        }

        private static void EnsureCache()
        {
            if (s_ScriptsByType != null)
            {
                return;
            }

            s_ScriptsByType = new Dictionary<Type, MonoScript>();
            foreach (MonoScript script in MonoImporter.GetAllRuntimeMonoScripts())
            {
                Type type = script.GetClass();
                if (type != null && typeof(ScriptableObject).IsAssignableFrom(type) && !type.ContainsGenericParameters)
                {
                    s_ScriptsByType.TryAdd(type, script);
                }
            }

            s_Candidates = new List<Type>(s_ScriptsByType.Keys);
            s_Candidates.Sort((a, b) => string.Compare(a.FullName, b.FullName, StringComparison.OrdinalIgnoreCase));
        }
    }
}
