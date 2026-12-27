using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// Base class for discovery rules: the ways a <see cref="ContentProfile"/> finds which assets of its content types
    /// it ships, such as "every asset in these folders". Projects add their own by deriving from it; the profile's add
    /// menu finds every rule class.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A rule is saved inside the profile, so its serialized fields are its settings: mark the class
    /// <c>[Serializable]</c> and give it a parameterless constructor. Rename a class with <c>[MovedFrom]</c> to keep
    /// profiles that use it.
    /// </para>
    /// <para>
    /// The same rule works in a profile's Include list (its assets are taken) and its Exclude list (its assets are left
    /// out). A rule only reads the project; it must not change assets.
    /// </para>
    /// </remarks>
    [Serializable]
    public abstract class DiscoveryRule
    {
        [Tooltip("Only assets of these types (or types derived from them). Empty: all of the profile's content types.")]
        [SerializeField] private List<MonoScript> m_OnlyTypes = new List<MonoScript>();

        /// <summary>The name shown in the profile's add menu and above the rule's settings.</summary>
        public virtual string DisplayName => ObjectNames.NicifyVariableName(GetType().Name.Replace("Rule", string.Empty));

        /// <summary>One line on what the rule finds, shown in the add menu and the profile inspector.</summary>
        public virtual string Description => string.Empty;

        /// <summary>
        /// Scripts of types that narrow this rule to assets of those types (or types derived from them). Empty means
        /// all of the profile's content types.
        /// </summary>
        public IReadOnlyList<MonoScript> OnlyTypes => m_OnlyTypes;

        /// <summary>
        /// Adds the assets this rule finds with <see cref="DiscoveryContext.Add"/>, and reports setup problems with
        /// <see cref="DiscoveryContext.Error"/> or <see cref="DiscoveryContext.Warning"/>.
        /// <see cref="DiscoveryContext.FindAssets"/> lists the candidates: main assets of the rule's types.
        /// </summary>
        public abstract void Discover(DiscoveryContext context);

        internal List<MonoScript> EditableOnlyTypes => m_OnlyTypes;
    }
}
