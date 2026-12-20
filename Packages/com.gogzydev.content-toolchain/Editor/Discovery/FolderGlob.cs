using System.Text;
using System.Text.RegularExpressions;

namespace ContentToolchain
{
    /// <summary>
    /// Matches project folder paths against glob patterns such as <c>**/Content</c> or <c>Assets/*/Data</c>:
    /// <c>**</c> is any number of folders (none included), <c>*</c> any part of one folder name, <c>?</c> one character.
    /// Case-insensitive, like asset paths on Windows and macOS.
    /// </summary>
    internal static class FolderGlob
    {
        /// <summary>Turns <paramref name="pattern"/> into a regex matching whole folder paths; null for an empty pattern.</summary>
        public static Regex ToRegex(string pattern)
        {
            if (string.IsNullOrWhiteSpace(pattern))
            {
                return null;
            }

            string glob = pattern.Trim().Replace('\\', '/').Trim('/');
            var regex = new StringBuilder("^");
            for (int i = 0; i < glob.Length; i++)
            {
                if (string.CompareOrdinal(glob, i, "**/", 0, 3) == 0)
                {
                    // Zero or more whole folders, each with its separator.
                    regex.Append("(?:[^/]+/)*");
                    i += 2;
                }
                else if (string.CompareOrdinal(glob, i, "/**", 0, 3) == 0 && i + 3 == glob.Length)
                {
                    // A trailing "/**": the folder itself or any folder inside it.
                    regex.Append("(?:/[^/]+)*");
                    i += 2;
                }
                else if (string.CompareOrdinal(glob, i, "**", 0, 2) == 0)
                {
                    regex.Append(".*");
                    i += 1;
                }
                else
                {
                    char c = glob[i];
                    regex.Append(c switch
                    {
                        '*' => "[^/]*",
                        '?' => "[^/]",
                        _ => Regex.Escape(c.ToString()),
                    });
                }
            }

            regex.Append('$');
            return new Regex(regex.ToString(), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        /// <summary>The innermost folder containing <paramref name="assetPath"/> that matches, or null.</summary>
        public static string FindMatchingFolder(Regex regex, string assetPath)
        {
            int slash = assetPath.LastIndexOf('/');
            while (slash > 0)
            {
                string folder = assetPath.Substring(0, slash);
                if (regex.IsMatch(folder))
                {
                    return folder;
                }

                slash = folder.LastIndexOf('/');
            }

            return null;
        }
    }
}
