using System;
using System.Collections.Generic;
using Unity.Loading;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ContentToolchain
{
    /// <summary>
    /// The one way game code reaches content, the same in editor Play mode (straight from the project, or from built
    /// directories) and in a player. Loads go through Unity's <see cref="Loadable{T}"/>, which counts references; release
    /// what you load with <see cref="Loadable{T}.Release"/>. Implement it to give game code your own loader, for example
    /// in tests.
    /// </summary>
    public interface IContentLoader
    {
        /// <summary>
        /// Every root of type <typeparamref name="T"/>, derived types included. Roots are loaded while their directory is
        /// registered; don't rely on their order.
        /// </summary>
        IReadOnlyList<T> GetRootAssets<T>() where T : Object;

        /// <summary>The content indexes of <paramref name="contentType"/> and its derived types, in priority order.</summary>
        IReadOnlyList<ContentIndex> GetIndexes(Type contentType);

        /// <summary>Loads the object, blocking until it's loaded. Throws when it can't be loaded, or before startup is ready.</summary>
        Loadable<T> Load<T>(LoadableObjectId id) where T : Object;

        /// <summary>Loads the object without blocking. Throws when it can't be loaded.</summary>
        Awaitable<Loadable<T>> LoadAsync<T>(LoadableObjectId id) where T : Object;
    }
}
