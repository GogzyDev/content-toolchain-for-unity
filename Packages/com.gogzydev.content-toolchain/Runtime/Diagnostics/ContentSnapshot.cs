#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using Unity.Content;
using Unity.Loading;
using UnityEngine;
using UnityEngine.Scripting;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>
    /// What content is registered and loaded at one moment, and which loader holds each object: the data of the Loaded
    /// Content window. Taken in editor Play mode directly, and in a development player on the editor's request, sent as
    /// JSON over the player connection; so it's plain serializable data. Release builds don't contain it.
    /// </summary>
    [Serializable, Preserve]
    internal sealed class ContentSnapshot
    {
        /// <summary>The editor asks a development player for a snapshot.</summary>
        public static readonly Guid REQUEST_MESSAGE = new Guid("3c6f0a52-8e1d-4b7a-9f24-6d0b5e8c1a73");

        /// <summary>The player's answer: a snapshot as UTF-8 JSON.</summary>
        public static readonly Guid SNAPSHOT_MESSAGE = new Guid("9a2e4d17-5b3c-4f8e-a061-7c9d2b4e6f15");

        // Unity names a registered directory's content namespace after its build name. Not documented, so a directory
        // whose namespace isn't found shows its roots without its other loaded objects.
        private const string k_NamespacePrefix = "ContentDir-";

        [Serializable, Preserve]
        public sealed class ObjectInfo
        {
            public string name;
            public string type;
            public string assembly;
            /// <summary>The object's <see cref="EntityId"/> as a number, to tell objects apart and select them in Play mode.</summary>
            public ulong id;

            /// <summary>The directory's build name; empty for project content.</summary>
            public string directory;

            /// <summary>
            /// Of an Indexed content type: loaded by key, so when no loader holds it, something loaded it and never
            /// released it. Other objects no loader holds are dependencies of loaded content.
            /// </summary>
            public bool indexed;
        }

        [Serializable, Preserve]
        public sealed class DirectoryInfo
        {
            public string buildName;
            public string source;
            public string path;
            public string buildTarget;
            public string unityVersion;
            public string builtAt;

            /// <summary>False when Unity's namespace for it wasn't found, so <see cref="loaded"/> is unknown.</summary>
            public bool loadedKnown;
            public int files;
            public List<ObjectInfo> roots = new List<ObjectInfo>();

            /// <summary>Loaded objects other than roots.</summary>
            public List<ObjectInfo> loaded = new List<ObjectInfo>();
        }

        [Serializable, Preserve]
        public sealed class LoaderInfo
        {
            public string name;
            public string createdBy;
            public List<ObjectInfo> loaded = new List<ObjectInfo>();
        }

        public string player;
        public bool projectContent;
        public bool ready;
        public bool waitingForStart;
        public List<string> errors = new List<string>();
        public List<DirectoryInfo> directories = new List<DirectoryInfo>();
        public List<LoaderInfo> loaders = new List<LoaderInfo>();

        public static ContentSnapshot Take()
        {
            var snapshot = new ContentSnapshot
            {
                player = Application.productName,
                projectContent = ContentDirectories.UsesProjectContent,
                ready = ContentDirectories.IsReady,
                waitingForStart = ContentDirectories.IsWaitingForStart,
            };
            snapshot.errors.AddRange(ContentDirectories.Errors);

            var namespaces = new Dictionary<string, ContentNamespace>();
            foreach (ContentNamespace ns in ContentNamespace.GetAll())
            {
                namespaces[ns.GetName()] = ns;
            }

            var directoryOf = new Dictionary<EntityId, string>();
            var indexedTypes = new List<Type>();
            foreach (ContentDirectory directory in ContentDirectories.Registered)
            {
                foreach (ContentIndex index in ContentLoadManager.GetRootAssets<ContentIndex>(directory.Handle))
                {
                    if (index != null && index.ContentType != null && !indexedTypes.Contains(index.ContentType))
                    {
                        indexedTypes.Add(index.ContentType);
                    }
                }
            }

            foreach (ContentDirectory directory in ContentDirectories.Registered)
            {
                var info = new DirectoryInfo
                {
                    buildName = directory.BuildName,
                    source = directory.Source.ToString(),
                    path = directory.Path,
                    buildTarget = directory.Info.BuildTarget,
                    unityVersion = directory.Info.UnityVersion,
                    builtAt = directory.Info.BuiltAt.ToString("u", System.Globalization.CultureInfo.InvariantCulture),
                };
                var roots = new HashSet<EntityId>();
                foreach (Object root in ContentLoadManager.GetRootAssets(directory.Handle))
                {
                    if (root != null)
                    {
                        info.roots.Add(Describe(root, directory.BuildName, indexedTypes));
                        roots.Add(root.GetEntityId());
                        directoryOf[root.GetEntityId()] = directory.BuildName;
                    }
                }

                if (namespaces.TryGetValue(k_NamespacePrefix + directory.BuildName, out ContentNamespace ns))
                {
                    info.loadedKnown = true;
                    var objects = new List<Object>();
                    foreach (ContentFile file in ContentLoadInterface.GetContentFiles(ns))
                    {
                        info.files++;
                        if (file.IsValid && file.LoadingStatus == LoadingStatus.Completed)
                        {
                            objects.AddRange(file.GetObjects());
                        }
                    }

                    foreach (Object loaded in WithoutScripts(objects))
                    {
                        if (!roots.Contains(loaded.GetEntityId()))
                        {
                            info.loaded.Add(Describe(loaded, directory.BuildName, indexedTypes));
                            directoryOf[loaded.GetEntityId()] = directory.BuildName;
                        }
                    }
                }

                snapshot.directories.Add(info);
            }

            var held = new List<Object>();
            foreach (LoadTracking.Entry entry in LoadTracking.Live())
            {
                var info = new LoaderInfo { name = entry.Name, createdBy = entry.CreatedBy };
                held.Clear();
                entry.Loader.GetLoaded(held);
                foreach (Object loaded in held)
                {
                    if (loaded != null)
                    {
                        info.loaded.Add(Describe(loaded, directoryOf.TryGetValue(loaded.GetEntityId(), out string name) ? name : string.Empty, indexedTypes));
                    }
                }

                snapshot.loaders.Add(info);
            }

            return snapshot;
        }

        private static ObjectInfo Describe(Object obj, string directory, List<Type> indexedTypes)
        {
            Type type = obj.GetType();
            bool indexed = indexedTypes.Exists(t => t.IsAssignableFrom(type));
            return new ObjectInfo { name = obj.name, type = type.FullName, assembly = type.Assembly.GetName().Name, id = EntityId.ToULong(obj.GetEntityId()), directory = directory, indexed = indexed };
        }

        // A content file keeps the scripts its objects use; in a player they show up as TextAssets (in the editor as
        // MonoScripts) named after the type. They're never what anyone loaded, so they're left out.
        private static IEnumerable<Object> WithoutScripts(List<Object> objects)
        {
            var typeNames = new HashSet<string>();
            foreach (Object obj in objects)
            {
                if (obj != null && !(obj is TextAsset))
                {
                    typeNames.Add(obj.GetType().Name);
                }
            }

            foreach (Object obj in objects)
            {
                if (obj == null || (obj is TextAsset && typeNames.Contains(obj.name)) || obj.GetType().Name == "MonoScript")
                {
                    continue;
                }

                yield return obj;
            }
        }
    }
}
#endif
