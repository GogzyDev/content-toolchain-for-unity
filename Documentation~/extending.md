# Extending

Content Toolchain has extension points where projects differ: which assets a profile takes, what's checked before a
build, what's recorded in a build, which directories a player registers, and how content is loaded. The **Extending**
sample uses each of them. The [API reference](xref:ContentToolchain) documents every type below.

## Discovery rules

Derive from `DiscoveryRule` in an editor assembly. The rule appears in every profile's Include and Exclude add menus,
and its serialized fields are edited in the profile:

```csharp
using ContentToolchain;
using UnityEditor;
using UnityEngine;

[System.Serializable]
public sealed class FestivalRule : DiscoveryRule
{
    [SerializeField] private string m_Festival;

    public override string Description => "Assets of one festival, wherever they are.";

    public override void Discover(DiscoveryContext context)
    {
        if (string.IsNullOrEmpty(m_Festival))
        {
            context.Error("Set the festival id this rule takes, such as 'harvest'.");
            return;
        }

        foreach (string path in context.FindAssets())
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) is IFestivalContent content && content.Festival == m_Festival)
            {
                context.Add(path, m_Festival);
            }
        }
    }
}
```

- `context.FindAssets(folders)` returns the assets of the profile's types (narrowed by the rule's **Only Types**), in
  the given folders or everywhere. `Add` takes an asset, with the reason the preview shows; `Error` and `Warning`
  report problems in the profile's checks.
- A rule only reads. It runs for the inspector's status and preview too, so keep it fast: reading asset labels or
  paths is cheaper than loading every candidate.
- Use `AssetDatabase` (paths, `FindAssets`, labels, GUIDs), not Unity Search queries. The search index takes in new and
  changed assets with a delay, and in batchmode it may not take them in at all, so a rule built on it quietly misses
  assets in exactly the builds that matter, those in CI.

## Checks

Derive from `ContentCheck` in an editor assembly. Every check runs with the built-in ones: in the inspector, before
each build and from the command line. Errors stop a build; warnings don't.

```csharp
public sealed class DisplayNameCheck : ContentCheck
{
    public override void CheckProfile(ProfileCheckContext context)
    {
        foreach (DiscoveredAsset asset in context.Discovery.Assets)
        {
            if (AssetDatabase.LoadAssetAtPath<ItemDefinition>(asset.Path) is { } item && string.IsNullOrEmpty(item.DisplayName))
            {
                context.Warning($"{item.name} has no display name.", item);
            }
        }
    }

    public override void CheckTogether(TogetherCheckContext context)
    {
        // context.Discoveries: every profile built or shipped together.
    }
}
```

Checks run in every profile, so a check that's about one kind of content should return early for profiles without it.
`ContentChecks.Run(profiles)` runs them all from code.

## Build events

`ContentBuildEvents` is raised by every content build: the editor's, a player build's, batchmode's and the CLI's.
Subscribe in an `[OnCodeLoaded]` method and unsubscribe in `[OnCodeUnloading]`.

| Event | When | What a handler can do |
| --- | --- | --- |
| `BuildStarting` | Before anything is built. | Read the profiles and target; `Fail(message)` stops the build. |
| `ProfileBuilding` | Before each profile is built. | Change `Roots`, add `Metadata` (short strings written to the directory's build info), `Fail(message)`. |
| `BuildFinished` | After the build, also when it failed. | Read the `ContentBuildResult`: upload, notify, record sizes. |

```csharp
private static void OnProfileBuilding(ProfileBuildingEventArgs args)
{
    args.Metadata["dlc"] = args.Profile.BuildName;
    args.Metadata["gameVersion"] = Application.version;
}
```

At runtime the metadata is in `ContentDirectory.Info.Metadata` and `DirectoryRegisteringEventArgs.Info.Metadata`, read
before anything loads from the directory (see [Skipping a directory](startup.md#skipping-a-directory)).

## Loaders

- **`ContentLoader<T>`:** override `Prepare` to sort, filter or check the roots once per change
  (see [Loading](loading.md)).
- **`IndexedContentLoader<T>`:** override `Load(entry)`, `LoadAsync(entry)` and `Release(entry)` to add caching
  policies, logging or checks. Call the base methods, which do the loading and caching; the key overloads go through
  them. The sample's `LimitedLanternLoader` keeps only the last three assets loaded.
- **`ContentLoader`:** the default `IContentLoader`, with virtual methods.
- **`IContentLoader`:** implement it to give game code a loader of your own, for example in tests. It replaces only
  what code calls on it: `ContentLoader<T>` and `IndexedContentLoader<T>` read the registered directories directly.

Loaders aren't tied to a dependency injection framework: create them with `new`, or register them in yours.

## Scripting the editor side

- `ContentProfiles.FindAll()` and `Find(name)` find profiles; `profile.Discover()` returns what it would build.
- `ContentBuilder.Build(profiles, options)` and `BuildAll(options)` build; `ContentBuildOptions` has
  `CleanBuildCache` and `PredictDuplicates`.
- `ContentPlayerLink` reads and sets a build profile's links; `ContentPlayerBuild.BuildPlayer` builds a player with its
  content.
