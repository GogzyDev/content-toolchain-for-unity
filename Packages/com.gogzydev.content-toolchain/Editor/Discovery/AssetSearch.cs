using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace ContentToolchain
{
    /// <summary>
    /// Finds main assets of given types. <c>AssetDatabase.FindAssets("t:Name")</c> matches the exact class name, so it
    /// queries every concrete type in each hierarchy, then checks the main type (a sub-asset of the type, or a type with
    /// the same name in another namespace, matches the query too).
    /// </summary>
    internal static class AssetSearch
    {
        /// <summary>Paths of main assets of <paramref name="types"/> or derived types, sorted, distinct.</summary>
        public static IReadOnlyList<string> FindMainAssets(IReadOnlyList<Type> types, IEnumerable<string> folders)
        {
            var paths = new SortedSet<string>(StringComparer.Ordinal);
            if (types == null || types.Count == 0)
            {
                return paths.ToList();
            }

            string[] searchFolders = folders?.Where(f => !string.IsNullOrEmpty(f)).Select(f => f.TrimEnd('/')).ToArray();
            if (searchFolders != null && searchFolders.Length == 0)
            {
                return paths.ToList();
            }

            var queried = new HashSet<string>(StringComparer.Ordinal);
            foreach (Type type in types.SelectMany(ConcreteTypes))
            {
                if (!queried.Add(type.Name))
                {
                    continue;
                }

                string filter = "t:" + type.Name;
                string[] guids = searchFolders == null ? AssetDatabase.FindAssets(filter) : AssetDatabase.FindAssets(filter, searchFolders);
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (GeneratedIndexes.Contains(path))
                    {
                        continue;
                    }

                    Type mainType = AssetDatabase.GetMainAssetTypeAtPath(path);
                    if (mainType != null && IsOfAny(mainType, types))
                    {
                        paths.Add(path);
                    }
                }
            }

            return paths.ToList();
        }

        /// <summary>Whether <paramref name="type"/> is one of <paramref name="types"/> or derives from one.</summary>
        public static bool IsOfAny(Type type, IReadOnlyList<Type> types)
        {
            foreach (Type candidate in types)
            {
                if (candidate.IsAssignableFrom(type))
                {
                    return true;
                }
            }

            return false;
        }

        private static IEnumerable<Type> ConcreteTypes(Type type)
        {
            if (!type.IsAbstract && !type.ContainsGenericParameters)
            {
                yield return type;
            }

            foreach (Type derived in TypeCache.GetTypesDerivedFrom(type))
            {
                if (!derived.IsAbstract && !derived.ContainsGenericParameters)
                {
                    yield return derived;
                }
            }
        }
    }
}
