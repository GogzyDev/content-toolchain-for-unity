using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ContentToolchain
{
    /// <summary>
    /// Finds the <c>[SerializeReference]</c> types content uses, from the <c>type: {class, ns, asm}</c> entries Unity
    /// writes into text assets (ScriptableObjects, prefabs and scenes alike, without loading them). Code stripping
    /// removes types reachable only through managed references, and a root that uses one then loads as null, so the
    /// player build preserves exactly these.
    /// </summary>
    internal static class ManagedReferenceTypes
    {
        // The class may be quoted and generic ('Column`1[[System.Int32, mscorlib]]'); ns and asm never hold commas.
        private static readonly Regex s_Entry = new Regex(@"^\s*type: \{class: (?<class>.*), ns: (?<ns>[^,]*), asm: (?<asm>[^,}]*)\}\s*$", RegexOptions.Compiled);
        private static readonly Regex s_Argument = new Regex(@"\[(?<type>[^\[\],]+), (?<asm>[^\[\],]+)\]", RegexOptions.Compiled);

        /// <summary>
        /// The types used in <paramref name="assetPaths"/>, as "assembly|full type name" (nested types with '/', generic
        /// types as their definition plus each type argument), sorted. Binary assets can't be read; they're added to
        /// <paramref name="unreadable"/>.
        /// </summary>
        public static List<string> In(IEnumerable<string> assetPaths, List<string> unreadable)
        {
            var types = new SortedSet<string>(StringComparer.Ordinal);
            foreach (string path in assetPaths)
            {
                if (!File.Exists(path) || path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                using var reader = new StreamReader(path);
                string first = reader.ReadLine();
                if (first == null || !first.StartsWith("%YAML", StringComparison.Ordinal))
                {
                    if (IsUnityAsset(path))
                    {
                        unreadable?.Add(path);
                    }

                    continue;
                }

                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.IndexOf("type: {class: ", StringComparison.Ordinal) >= 0)
                    {
                        Add(line, types);
                    }
                }
            }

            return types.ToList();
        }

        /// <summary>Splits an entry from <see cref="In"/> into its assembly and type name.</summary>
        public static (string Assembly, string Type) Split(string entry)
        {
            int bar = entry.IndexOf('|');
            return (entry.Substring(0, bar), entry.Substring(bar + 1));
        }

        private static void Add(string line, SortedSet<string> types)
        {
            Match match = s_Entry.Match(line);
            if (!match.Success)
            {
                return;
            }

            string name = match.Groups["class"].Value.Trim().Trim('\'', '"');
            string ns = match.Groups["ns"].Value.Trim();
            string assembly = match.Groups["asm"].Value.Trim();
            if (name.Length == 0 || assembly.Length == 0)
            {
                return; // A null reference.
            }

            int generic = name.IndexOf('[');
            if (generic >= 0)
            {
                foreach (Match argument in s_Argument.Matches(name.Substring(generic)))
                {
                    types.Add($"{argument.Groups["asm"].Value.Trim()}|{argument.Groups["type"].Value.Trim().Replace('+', '/')}");
                }

                name = name.Substring(0, generic);
            }

            types.Add($"{assembly}|{(ns.Length > 0 ? ns + "." : string.Empty)}{name}");
        }

        // Files Unity serializes itself; other binary files (textures, audio) never hold managed references.
        private static bool IsUnityAsset(string path)
        {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            return extension == ".asset" || extension == ".prefab" || extension == ".unity" || extension == ".mat" || extension == ".controller";
        }
    }
}
