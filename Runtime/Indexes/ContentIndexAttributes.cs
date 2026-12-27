using System;

namespace ContentToolchain
{
    /// <summary>
    /// Marks the field that identifies each asset of an Indexed content type, so it can be found by key without loading
    /// the others. Use it on one field per type, of a type Unity serializes: a string, a number, an enum, or a
    /// serializable struct (which should implement <see cref="IEquatable{T}"/>). A profile can choose another field instead.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ContentKeyAttribute : Attribute
    {
    }

    /// <summary>
    /// Marks a field whose value is copied into the content index of an Indexed content type, so queries can filter on it
    /// without loading any asset. A profile can choose other fields instead.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ContentIndexValueAttribute : Attribute
    {
    }
}
