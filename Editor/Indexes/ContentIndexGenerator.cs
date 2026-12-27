using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>
    /// Makes the <see cref="ContentIndex"/> of one Indexed content type from a profile's assets of that type. Builds save
    /// it as the type's root; Play mode uses it straight from memory. Checks use it to find duplicate and empty keys.
    /// </summary>
    internal static class ContentIndexGenerator
    {
        /// <summary>The fields an index is made from, or the problems that stop it.</summary>
        public sealed class Plan
        {
            public IndexFields.Field Key;
            public List<IndexFields.Field> Values = new List<IndexFields.Field>();
            public List<CheckIssueDraft> Problems = new List<CheckIssueDraft>();

            public bool HasErrors => Problems.Any(p => p.Severity == CheckSeverity.Error);
        }

        /// <summary>A problem found while planning or generating, before it's reported against a profile.</summary>
        public readonly struct CheckIssueDraft
        {
            public CheckIssueDraft(CheckSeverity severity, string message, Object context = null)
            {
                Severity = severity;
                Message = message;
                Context = context;
            }

            public CheckSeverity Severity { get; }

            public string Message { get; }

            public Object Context { get; }
        }

        /// <summary>An index with the problems found making it, and each asset's key, for the inspector.</summary>
        public sealed class Result
        {
            public ContentIndex Index;
            public Plan Plan;
            public Dictionary<string, string> KeysByPath = new Dictionary<string, string>(StringComparer.Ordinal);

            public bool HasErrors => Plan.HasErrors;
        }

        /// <summary>Which fields an Indexed entry uses, and whether they can be indexed. Reads no assets.</summary>
        public static Plan MakePlan(ContentType entry)
        {
            var plan = new Plan();
            Type type = entry.Type;
            if (type == null)
            {
                return plan;
            }

            if (entry.KeyPath != null)
            {
                plan.Key = IndexFields.Resolve(type, entry.KeyPath, out string problem);
                if (problem != null)
                {
                    plan.Problems.Add(new CheckIssueDraft(CheckSeverity.Error, $"the key of {type.Name}: {problem} Pick the key again in the content type entry.", entry.Script));
                }
            }
            else
            {
                plan.Key = IndexFields.KeyFromAttribute(type, out string problem);
                if (problem != null)
                {
                    plan.Problems.Add(new CheckIssueDraft(CheckSeverity.Error, problem, entry.Script));
                }
                else if (plan.Key == null)
                {
                    plan.Problems.Add(new CheckIssueDraft(CheckSeverity.Error, $"{type.Name} is Indexed but has no key. Mark the field that identifies each asset with [ContentKey], or choose it in the content type entry.", entry.Script));
                }
            }

            if (plan.Key != null)
            {
                string refusal = IndexFields.Refusal(plan.Key.Type);
                if (refusal != null)
                {
                    plan.Problems.Add(new CheckIssueDraft(CheckSeverity.Error, $"the key {type.Name}.{plan.Key.Path} can't be indexed: {refusal}", entry.Script));
                    plan.Key = null;
                }
                else if (!IndexFields.IsEquatableKey(plan.Key.Type))
                {
                    plan.Problems.Add(new CheckIssueDraft(CheckSeverity.Warning, $"the key {type.Name}.{plan.Key.Path} is a struct that doesn't implement IEquatable<{plan.Key.Type.Name}>, so every lookup compares by reflection and allocates. Implement IEquatable<{plan.Key.Type.Name}>.", entry.Script));
                }
            }

            List<IndexFields.Field> values = entry.ValuePaths.Count > 0
                ? entry.ValuePaths.Select(path => ResolveValue(type, path, entry, plan)).Where(f => f != null).ToList()
                : IndexFields.ValuesFromAttributes(type);
            foreach (IndexFields.Field value in values)
            {
                string refusal = IndexFields.Refusal(value.Type);
                if (refusal != null)
                {
                    plan.Problems.Add(new CheckIssueDraft(CheckSeverity.Error, $"the value {type.Name}.{value.Path} can't be indexed: {refusal}", entry.Script));
                }
                else if (plan.Key != null && value.Path == plan.Key.Path || plan.Values.Any(v => v.Path == value.Path))
                {
                    plan.Problems.Add(new CheckIssueDraft(CheckSeverity.Warning, $"the value {type.Name}.{value.Path} is chosen twice or is the key; it's stored once.", entry.Script));
                }
                else
                {
                    plan.Values.Add(value);
                }
            }

            return plan;
        }

        private static IndexFields.Field ResolveValue(Type type, string path, ContentType entry, Plan plan)
        {
            IndexFields.Field field = IndexFields.Resolve(type, path, out string problem);
            if (problem != null)
            {
                plan.Problems.Add(new CheckIssueDraft(CheckSeverity.Error, $"a value of {type.Name}: {problem} Remove it from the content type entry, or pick it again.", entry.Script));
            }

            return field;
        }

        /// <summary>Makes the index of <paramref name="entry"/>'s type from <paramref name="assetPaths"/>, in that order.</summary>
        public static Result Generate(ContentType entry, IReadOnlyList<string> assetPaths)
        {
            var result = new Result { Plan = MakePlan(entry) };
            Plan plan = result.Plan;
            if (plan.HasErrors || plan.Key == null)
            {
                return result;
            }

            ContentIndex index = ScriptableObject.CreateInstance<ContentIndex>();
            index.name = $"{entry.Type.Name} Index";
            index.Initialize(entry.Type, plan.Key.Path);
            foreach (IndexFields.Field field in new[] { plan.Key }.Concat(plan.Values))
            {
                index.AddColumn(NewColumn(field));
            }

            var owners = new Dictionary<object, string>();
            var values = new object[plan.Values.Count + 1];
            foreach (string path in assetPaths)
            {
                Object asset = AssetDatabase.LoadMainAssetAtPath(path);
                if (asset == null)
                {
                    continue;
                }

                values[0] = plan.Key.Read(asset);
                for (int i = 0; i < plan.Values.Count; i++)
                {
                    values[i + 1] = plan.Values[i].Read(asset);
                }

                object key = values[0];
                result.KeysByPath[path] = key?.ToString();
                if (key == null || key is string text && text.Length == 0)
                {
                    plan.Problems.Add(new CheckIssueDraft(CheckSeverity.Error, $"'{path}' has an empty key ({entry.Type.Name}.{plan.Key.Path}). Give it one.", asset));
                    continue;
                }

                if (owners.TryGetValue(key, out string owner))
                {
                    plan.Problems.Add(new CheckIssueDraft(CheckSeverity.Error, $"'{path}' and '{owner}' have the same key '{key}' ({entry.Type.Name}.{plan.Key.Path}). Keys must be unique; change one.", asset));
                    continue;
                }

                owners[key] = path;
                index.AddEntry(LoadableObjectIdEditorUtility.CreateLoadableObjectId(asset), values);
            }

            result.Index = index;
            return result;
        }

        private static ContentIndexColumn NewColumn(IndexFields.Field field)
        {
            Type columnType = typeof(ContentIndexColumn<>).MakeGenericType(field.Type);
            return (ContentIndexColumn)Activator.CreateInstance(columnType, BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { field.Path }, null);
        }
    }
}
