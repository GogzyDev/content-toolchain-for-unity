using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>A loader that can say what it holds, so the Loaded Content window can show who loaded what.</summary>
    internal interface ITrackedLoader
    {
        /// <summary>Adds the objects this loader loaded and hasn't released.</summary>
        void GetLoaded(List<Object> loaded);
    }

    /// <summary>
    /// The live loaders, in the editor and in development builds, for the Loaded Content window. Loaders are held weakly:
    /// one collected without being disposed drops out, and what it loaded shows as held by no loader, which is the leak
    /// the window points out. Release builds compile the calls away.
    /// </summary>
    internal static class LoadTracking
    {
        /// <summary>A live loader and where it was created.</summary>
        public readonly struct Entry
        {
            public Entry(ITrackedLoader loader, string name, string createdBy)
            {
                Loader = loader;
                Name = name;
                CreatedBy = createdBy;
            }

            public ITrackedLoader Loader { get; }
            public string Name { get; }
            public string CreatedBy { get; }
        }

        private sealed class Registration
        {
            public WeakReference<ITrackedLoader> Loader;
            public string Name;
            public string CreatedBy;
        }

        private static readonly List<Registration> s_Loaders = new List<Registration>();
        private static readonly Assembly k_Package = typeof(LoadTracking).Assembly;

        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        public static void Add(ITrackedLoader loader)
        {
            lock (s_Loaders)
            {
                foreach (Registration registration in s_Loaders)
                {
                    if (registration.Loader.TryGetTarget(out ITrackedLoader existing) && existing == loader)
                    {
                        return;
                    }
                }

                s_Loaders.Add(new Registration { Loader = new WeakReference<ITrackedLoader>(loader), Name = TypeName(loader.GetType()), CreatedBy = Caller() });
            }
        }

        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        public static void Remove(ITrackedLoader loader)
        {
            lock (s_Loaders)
            {
                s_Loaders.RemoveAll(r => !r.Loader.TryGetTarget(out ITrackedLoader existing) || existing == loader);
            }
        }

        /// <summary>The live loaders, in the order they were created.</summary>
        public static List<Entry> Live()
        {
            var live = new List<Entry>();
            lock (s_Loaders)
            {
                s_Loaders.RemoveAll(r => !r.Loader.TryGetTarget(out _));
                foreach (Registration registration in s_Loaders)
                {
                    if (registration.Loader.TryGetTarget(out ITrackedLoader loader))
                    {
                        live.Add(new Entry(loader, registration.Name, registration.CreatedBy));
                    }
                }
            }

            return live;
        }

        /// <summary>"IndexedContentLoader&lt;Weapon&gt;" rather than "IndexedContentLoader`1".</summary>
        internal static string TypeName(Type type)
        {
            if (!type.IsGenericType)
            {
                return type.Name;
            }

            string name = type.Name;
            int tick = name.IndexOf('`');
            var arguments = new List<string>();
            foreach (Type argument in type.GetGenericArguments())
            {
                arguments.Add(TypeName(argument));
            }

            return (tick < 0 ? name : name.Substring(0, tick)) + "<" + string.Join(", ", arguments) + ">";
        }

        // The first method outside the package on the stack: the game code that created the loader.
        private static string Caller()
        {
            StackFrame[] frames = new StackTrace(2, false).GetFrames();
            if (frames == null)
            {
                return null;
            }

            foreach (StackFrame frame in frames)
            {
                MethodBase method = frame.GetMethod();
                Type type = method?.DeclaringType;
                if (type == null || type.Assembly == k_Package)
                {
                    continue;
                }

                // An async method or iterator runs in a generated "<Name>d__0" type nested in the real one.
                string methodName = method.Name;
                if (type.Name.StartsWith("<", StringComparison.Ordinal) && type.DeclaringType != null)
                {
                    int end = type.Name.IndexOf('>');
                    methodName = end > 1 ? type.Name.Substring(1, end - 1) : methodName;
                    type = type.DeclaringType;
                }

                // A lambda or local function is "<Name>b__0_0" or "<Name>g__Local|0_0": keep the method it's in.
                if (methodName.StartsWith("<", StringComparison.Ordinal))
                {
                    int end = methodName.IndexOf('>');
                    methodName = end > 1 ? methodName.Substring(1, end - 1) : methodName.Trim('<', '>');
                }

                return TypeName(type) + "." + methodName;
            }

            return null;
        }
    }
}
