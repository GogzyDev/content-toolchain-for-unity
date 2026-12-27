# Loading content

Game code reaches content through loaders. They work the same in a player and in editor Play mode, where content
comes from the project or from built directories, so code never checks which.

## Wait for startup

In a player, shipped directories register before the first scene's `Awake` (in the default Automatic startup mode),
but WebGL downloads them first, and Manual mode waits for your call. Await readiness before reading content:

```csharp
await ContentDirectories.WaitUntilReadyAsync();
```

It returns at once when startup is done, and in Play mode with project content. The loaders' async methods wait by
themselves; their blocking methods throw before startup is ready. See [Startup](startup.md).

## Roots: ContentLoader&lt;T&gt;

`ContentLoader<T>` holds the roots of one type, derived types included, and follows directories as they're
registered and unregistered:

```csharp
var zones = new ContentLoader<ZoneDefinition>();
foreach (ZoneDefinition zone in zones.Roots) { ... }
zones.Changed += RefreshZoneList;   // a DLC arrived, or a mod was removed
...
zones.Dispose();
```

Roots are sorted by name. Derive from it and override `Prepare` to sort, filter or check them once per change rather
than on every read:

```csharp
public sealed class ZoneLoader : ContentLoader<ZoneDefinition>
{
    protected override void Prepare(List<ZoneDefinition> roots)
    {
        roots.RemoveAll(zone => zone.Hidden);
        roots.Sort((a, b) => a.Order.CompareTo(b.Order));
    }
}
```

Roots load with their directory, so disposing a loader releases nothing; it only stops following changes.

## Indexed content

`IndexedContentLoader<T>` finds, queries and loads Indexed types by key. See [Content indexes](content-indexes.md).

## Loadable references

A root's other assets are referenced with Unity's `Loadable<T>` (or `LoadableObjectId`), so they load only when
needed:

```csharp
[SerializeField] private Loadable<Sprite> m_Icon;

Loadable<Sprite> icon = m_Icon;
Sprite sprite = await icon.LoadAsync();
...
icon.Release();
```

`Loadable<T>` counts per reference, not per call. Each `Loadable` value holds one load, shared by its copies: loading
it twice and releasing it once releases it, and two fields with the same id count twice. The object unloads a frame
or two after every reference holding it is released, and a C# reference to it then points to a destroyed object.
Extra `Release` calls are harmless.

Release before the directory holding the asset is unregistered. Unregistering destroys the directory's objects at
once, without a warning: a `Loadable` loaded from it then still reports `Loaded`, but its target is destroyed. The
loaders release what they hold by themselves. A plain (non-loadable) reference
from a root loads with the root.

`IContentLoader`, implemented by `ContentLoader`, is the non-generic entry point: `GetRootAssets<T>()`,
`GetIndexes(type)`, `Load<T>(id)` and `LoadAsync<T>(id)` for a `LoadableObjectId`. Code that takes an `IContentLoader`
can be given a test double.

## Scenes

Scenes can't be roots. A root references a scene by `LoadableSceneId`, and the scene is built into the root's
directory. Load it with `SceneManager`:

```csharp
await SceneManager.LoadSceneAsync(zone.Scene, new LoadSceneParameters(LoadSceneMode.Single));
```

In Play mode with project content nothing is built, and Unity loads a scene that isn't in the build's scene list only
through `EditorSceneManager`:

```csharp
private static AsyncOperation LoadScene(LoadableSceneId scene, LoadSceneParameters parameters)
{
#if UNITY_EDITOR
    if (ContentDirectories.UsesProjectContent)
    {
        string guid = UnityEditor.LoadableSceneIdEditorUtility.LoadableSceneIdToGuid(scene);
        string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
        return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, parameters);
    }
#endif
    return SceneManager.LoadSceneAsync(scene, parameters);
}
```

The Getting Started sample's `ZoneScenes` does the same.

A game usually has a small boot scene in the player's scene list that awaits `WaitUntilReadyAsync` and then loads its
first real scene by id. Content Toolchain doesn't include such a bootstrap, so the game stays in charge of its flow.
