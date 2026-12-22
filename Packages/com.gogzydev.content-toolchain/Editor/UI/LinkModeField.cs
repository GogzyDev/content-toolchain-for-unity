using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace ContentToolchain
{
    /// <summary>
    /// A dropdown for one content profile's mode in one player, with "Not Linked" as the first choice, so linking,
    /// changing and unlinking is one control wherever links are edited.
    /// </summary>
    internal sealed class LinkModeField : DropdownField
    {
        private static readonly List<string> s_Choices = new List<string> { "Not Linked", "Build and Include", "Build", "Include" };

        public LinkModeField(string label, ContentBuildMode? mode, Action<ContentBuildMode?> changed) : base(label, s_Choices, Index(mode))
        {
            tooltip = "Build and Include: built before the player and shipped in it. Build: built before the player, shipped separately (DLC). Include: the last build is shipped without rebuilding.";
            AddToClassList(alignedFieldUssClassName);
            this.RegisterValueChangedCallback(_ => changed(index == 0 ? null : (ContentBuildMode?)(ContentBuildMode)(index - 1)));
        }

        /// <summary>How <paramref name="mode"/> is shown, the same as in the dropdown.</summary>
        public static string Label(ContentBuildMode mode)
        {
            return s_Choices[Index(mode)];
        }

        private static int Index(ContentBuildMode? mode)
        {
            return mode == null ? 0 : (int)mode.Value + 1;
        }
    }
}
