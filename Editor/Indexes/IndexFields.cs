using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>
    /// The fields of a content type that can be an index's key or values: what Unity serializes, followed into
    /// serializable structs and classes, by property path. Values are read by reflection along the same path, so the
    /// index holds exactly what the field holds.
    /// </summary>
    internal static class IndexFields
    {
        private const int k_MaxDepth = 4;

        /// <summary>One field, by property path, with its type and the fields that lead to it.</summary>
        public sealed class Field
        {
            public Field(string path, IReadOnlyList<FieldInfo> chain)
            {
                Path = path;
                Chain = chain;
            }

            public string Path { get; }

            public IReadOnlyList<FieldInfo> Chain { get; }

            public Type Type => Chain[Chain.Count - 1].FieldType;

            public object Read(object target)
            {
                object value = target;
                foreach (FieldInfo field in Chain)
                {
                    if (value == null)
                    {
                        return null;
                    }

                    value = field.GetValue(value);
                }

                return value;
            }
        }

        /// <summary>Every serialized field of <paramref name="type"/> that can be a key or value, by property path.</summary>
        public static List<Field> Eligible(Type type)
        {
            var fields = new List<Field>();
            Collect(type, string.Empty, new List<FieldInfo>(), fields, 0);
            return fields;
        }

        /// <summary>The field at <paramref name="path"/>, or null with the reason.</summary>
        public static Field Resolve(Type type, string path, out string problem)
        {
            problem = null;
            var chain = new List<FieldInfo>();
            Type current = type;
            foreach (string name in path.Split('.'))
            {
                FieldInfo field = SerializedFields(current).FirstOrDefault(f => f.Name == name);
                if (field == null)
                {
                    problem = $"{type.Name} has no serialized field '{path}'.";
                    return null;
                }

                chain.Add(field);
                current = field.FieldType;
            }

            return new Field(path, chain);
        }

        /// <summary>The field marked <see cref="ContentKeyAttribute"/>, or null; <paramref name="problem"/> says when there are several.</summary>
        public static Field KeyFromAttribute(Type type, out string problem)
        {
            List<Field> marked = Eligible(type).Where(f => f.Chain[f.Chain.Count - 1].IsDefined(typeof(ContentKeyAttribute), true)).ToList();
            problem = marked.Count > 1 ? $"{type.Name} marks {marked.Count} fields with [ContentKey] ({string.Join(", ", marked.Select(f => f.Path))}); mark one, or choose the key in the profile." : null;
            return marked.FirstOrDefault();
        }

        /// <summary>The fields marked <see cref="ContentIndexValueAttribute"/>.</summary>
        public static List<Field> ValuesFromAttributes(Type type)
        {
            return Eligible(type).Where(f => f.Chain[f.Chain.Count - 1].IsDefined(typeof(ContentIndexValueAttribute), true)).ToList();
        }

        /// <summary>Null when values of <paramref name="type"/> can be stored in an index; otherwise why not.</summary>
        public static string Refusal(Type type)
        {
            if (typeof(Object).IsAssignableFrom(type))
            {
                return "it's a reference to an asset, which would load with the index. Index a key or an id of the asset instead.";
            }

            if (type.IsArray || type.IsGenericType && typeof(IList).IsAssignableFrom(type))
            {
                return "it's an array or a list, and Unity can't store lists of lists.";
            }

            if (type.IsInterface || type.IsAbstract)
            {
                return "it's an interface or abstract type, which Unity serializes only by reference.";
            }

            if (!IsSerializableValue(type))
            {
                return "Unity doesn't serialize it. Use a primitive, a string, an enum, or a [Serializable] struct or class.";
            }

            string nested = NestedObjectReference(type, 0);
            return nested != null ? $"it contains {nested}, a reference to an asset, which would load with the index." : null;
        }

        /// <summary>True for struct keys that compare without boxing.</summary>
        public static bool IsEquatableKey(Type type)
        {
            return !type.IsValueType || type.IsPrimitive || type.IsEnum || typeof(IEquatable<>).MakeGenericType(type).IsAssignableFrom(type);
        }

        private static void Collect(Type type, string prefix, List<FieldInfo> chain, List<Field> fields, int depth)
        {
            foreach (FieldInfo field in SerializedFields(type))
            {
                var fieldChain = new List<FieldInfo>(chain) { field };
                string path = prefix + field.Name;
                if (Refusal(field.FieldType) == null)
                {
                    fields.Add(new Field(path, fieldChain));
                }

                if (depth < k_MaxDepth && IsComposite(field.FieldType))
                {
                    Collect(field.FieldType, path + ".", fieldChain, fields, depth + 1);
                }
            }
        }

        private static IEnumerable<FieldInfo> SerializedFields(Type type)
        {
            var seen = new HashSet<string>();
            for (Type current = type; current != null && current != typeof(ScriptableObject) && current != typeof(object) && current != typeof(ValueType); current = current.BaseType)
            {
                foreach (FieldInfo field in current.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    bool serialized = field.IsPublic ? !field.IsNotSerialized : field.IsDefined(typeof(SerializeField), true);
                    if (serialized && !field.IsInitOnly && !field.IsDefined(typeof(SerializeReference), true) && seen.Add(field.Name))
                    {
                        yield return field;
                    }
                }
            }
        }

        private static bool IsSerializableValue(Type type)
        {
            return type.IsPrimitive || type.IsEnum || type == typeof(string)
                || type.Namespace != null && type.Namespace.StartsWith("UnityEngine", StringComparison.Ordinal) && type.IsValueType
                || type.IsDefined(typeof(SerializableAttribute), false) && !type.IsGenericTypeDefinition;
        }

        private static bool IsComposite(Type type)
        {
            return !type.IsPrimitive && !type.IsEnum && type != typeof(string) && !typeof(Object).IsAssignableFrom(type)
                && !type.IsArray && !(type.IsGenericType && typeof(IList).IsAssignableFrom(type))
                && type.IsDefined(typeof(SerializableAttribute), false);
        }

        private static string NestedObjectReference(Type type, int depth)
        {
            if (depth > k_MaxDepth || !IsComposite(type))
            {
                return null;
            }

            foreach (FieldInfo field in SerializedFields(type))
            {
                Type fieldType = field.FieldType.IsArray ? field.FieldType.GetElementType() : field.FieldType.IsGenericType && typeof(IList).IsAssignableFrom(field.FieldType) ? field.FieldType.GetGenericArguments()[0] : field.FieldType;
                if (typeof(Object).IsAssignableFrom(fieldType))
                {
                    return $"the field {type.Name}.{field.Name}";
                }

                string nested = NestedObjectReference(fieldType, depth + 1);
                if (nested != null)
                {
                    return nested;
                }
            }

            return null;
        }
    }
}
