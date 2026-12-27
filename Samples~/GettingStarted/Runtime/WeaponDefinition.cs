using UnityEngine;

namespace ContentToolchain.Samples.GettingStarted
{
    /// <summary>
    /// An item the player fights with. The content profiles list weapons as an <b>Indexed</b> type: they derive from
    /// <see cref="ItemDefinition"/>, but the most specific type in a profile wins, so weapons aren't roots. Each content
    /// directory gets an index of its weapons instead, holding the key and a few values of each, so the Armory can list,
    /// filter and sort them without loading any; only the weapon you select is loaded.
    /// </summary>
    /// <remarks>
    /// The key and the values are chosen here with <see cref="ContentKeyAttribute"/> and
    /// <see cref="ContentIndexValueAttribute"/>; a content profile can choose other fields instead. Index columns are
    /// named after their fields, which the constants below spell out for queries.
    /// </remarks>
    [CreateAssetMenu(menuName = "Lanternfall/Weapon", order = 1)]
    public sealed class WeaponDefinition : ItemDefinition
    {
        /// <summary>The index column of <see cref="DamageType"/>.</summary>
        public const string DAMAGE_TYPE_COLUMN = nameof(m_DamageType);

        /// <summary>The index column of <see cref="Damage"/>.</summary>
        public const string DAMAGE_COLUMN = nameof(m_Damage);

        [Tooltip("A unique id, the key the weapon is found by. Never change it once it has shipped: saves refer to it.")]
        [ContentKey]
        [SerializeField] private string m_Id = "";

        [Tooltip("The element of every hit.")]
        [ContentIndexValue]
        [SerializeField] private DamageType m_DamageType = DamageType.Physical;

        [Tooltip("Damage of a normal hit.")]
        [ContentIndexValue]
        [SerializeField, Min(0)] private int m_Damage = 10;

        [Tooltip("Attacks per second.")]
        [SerializeField, Min(0.1f)] private float m_AttackRate = 1.5f;

        /// <summary>The key the weapon is found by.</summary>
        public string Id => m_Id;

        /// <summary>The element of every hit.</summary>
        public DamageType DamageType => m_DamageType;

        /// <summary>Damage of a normal hit.</summary>
        public int Damage => m_Damage;

        /// <summary>Attacks per second.</summary>
        public float AttackRate => m_AttackRate;
    }
}
