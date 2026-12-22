using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEditor.UnityLinker;

namespace ContentToolchain
{
    /// <summary>
    /// Keeps code stripping from breaking the content a player is built with. UnityLinker keeps ScriptableObject types
    /// and their plain fields, but strips types reachable only through <c>[SerializeReference]</c>, and a root using one
    /// then loads as null. This preserves exactly the managed-reference types used by the content the build profile
    /// links (built and shipped), as recorded by its last build for the target. Content built later relies on the
    /// project's own <c>[Preserve]</c>, <c>[RequireDerived]</c> or link.xml.
    /// </summary>
    internal sealed class ContentLinkXml : IUnityLinkerProcessor
    {
        private const string k_File = "Library/ContentToolchain/link.xml";

        public int callbackOrder => 0;

        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
        {
            BuildTarget target = report.summary.platform;
            ContentPlayerLink link = ContentPlayerLink.Of(BuildProfile.GetActiveBuildProfile());
            var guids = new HashSet<string>(link != null ? link.Profiles.Select(e => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(e.Profile))) : Enumerable.Empty<string>());
            List<string> types = ContentBuildHistory.LoadAll(target).Where(e => guids.Contains(e.ProfileGuid)).SelectMany(e => e.ManagedReferenceTypes ?? new List<string>()).Distinct().ToList();

            Directory.CreateDirectory(Path.GetDirectoryName(k_File));
            File.WriteAllText(k_File, Write(types));
            return Path.GetFullPath(k_File);
        }

        /// <summary>A link.xml preserving <paramref name="types"/> ("assembly|type", as <see cref="ManagedReferenceTypes"/> gives them).</summary>
        internal static string Write(IEnumerable<string> types)
        {
            var xml = new StringBuilder("<linker>\n");
            foreach (IGrouping<string, string> assembly in types.Select(ManagedReferenceTypes.Split).GroupBy(t => t.Assembly, t => t.Type).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                xml.Append($"  <assembly fullname=\"{SecurityElement.Escape(assembly.Key)}\">\n");
                foreach (string type in assembly.Distinct().OrderBy(t => t, StringComparer.Ordinal))
                {
                    xml.Append($"    <type fullname=\"{SecurityElement.Escape(type)}\" preserve=\"all\"/>\n");
                }

                xml.Append("  </assembly>\n");
            }

            return xml.Append("</linker>\n").ToString();
        }
    }
}
