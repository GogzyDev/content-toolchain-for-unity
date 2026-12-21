using UnityEditor;

namespace ContentToolchain
{
    /// <summary>
    /// Mistakes in where and how a profile is built: an output folder Unity would import or a build would refuse to
    /// replace, LZMA compression, and type trees turned off without knowing what that costs.
    /// </summary>
    internal sealed class OutputCheck : ContentCheck
    {
        public override void CheckProfile(ProfileCheckContext context)
        {
            ContentProfile profile = context.Profile;
            string output = ContentOutputPath.Resolve(profile, EditorUserBuildSettings.activeBuildTarget);
            if (output == null)
            {
                context.Error("its output path is empty. Set the folder to build into, such as Builds/Content/{Platform}/{Name}.");
            }
            else
            {
                string problem = ContentBuilder.CheckOutputFolder(output);
                if (problem != null)
                {
                    context.Error(problem);
                }
            }

            if (profile.Compression == ContentCompression.LZMA)
            {
                context.Warning("it uses LZMA compression, which makes the directory very slow to load: registering one with 200 assets (6 MB) took over a minute, against under 25 ms with LZ4. Use LZ4 Runtime (the default) or LZ4.");
            }

            if (!profile.WriteTypeTrees)
            {
                context.Warning("type trees are off. A player then loads this directory correctly only if its content types' fields match exactly; after a change it loads corrupted data without an error, and the editor can't load the directory at all. Keep them on unless size matters more.");
            }
        }
    }
}
