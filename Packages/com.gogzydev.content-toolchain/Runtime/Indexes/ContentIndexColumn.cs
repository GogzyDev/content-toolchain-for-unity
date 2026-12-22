using System;
using System.Collections.Generic;
using UnityEngine;

namespace ContentToolchain
{
    /// <summary>
    /// One column of a <see cref="ContentIndex"/>: the values of one field, one per entry. Get a typed column with
    /// <see cref="ContentIndex.GetColumn{T}"/> to read values without boxing.
    /// </summary>
    [Serializable]
    public abstract class ContentIndexColumn
    {
        [SerializeField] private string m_Name;

        private protected ContentIndexColumn(string name)
        {
            m_Name = name;
        }

        /// <summary>The field's property path in the content type, such as <c>category</c> or <c>stats.level</c>.</summary>
        public string Name => m_Name;

        /// <summary>The type of the values.</summary>
        public abstract Type ValueType { get; }

        /// <summary>How many values the column has: one per entry.</summary>
        public abstract int Count { get; }

        internal abstract void AddBoxed(object value);

        /// <summary>The value of <paramref name="entry"/>, boxed; for merging indexes, not for queries.</summary>
        internal abstract object GetBoxed(int entry);
    }

    /// <summary>The values of one field, typed, one per entry of a <see cref="ContentIndex"/>.</summary>
    [Serializable]
    public sealed class ContentIndexColumn<T> : ContentIndexColumn
    {
        [SerializeField] private List<T> m_Values = new List<T>();

        internal ContentIndexColumn(string name) : base(name)
        {
        }

        /// <inheritdoc/>
        public override Type ValueType => typeof(T);

        /// <inheritdoc/>
        public override int Count => m_Values.Count;

        /// <summary>The value of <paramref name="entry"/>.</summary>
        public T this[int entry] => m_Values[entry];

        /// <summary>Every value, in entry order.</summary>
        public IReadOnlyList<T> Values => m_Values;

        internal override object GetBoxed(int entry)
        {
            return m_Values[entry];
        }

        internal override void AddBoxed(object value)
        {
            m_Values.Add(value is T typed ? typed : default);
        }
    }
}
