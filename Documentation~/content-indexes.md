# Content indexes

Roots load when their directory is registered. That's right for a few dozen zones, but a game with thousands of items
would load all of them at startup. Make such a type **Indexed** in the content profile instead: the build then
generates a **content index** for it, a small asset that holds each asset's key, a loadable reference to it, and
optional **baked values**. Only the index loads with the directory; assets load one by one, by key, when the game
asks for them, and queries over the baked values run without loading anything.

## Key and values

Mark the fields in the content type:

```csharp
using ContentToolchain;
using UnityEngine;

public sealed class WeaponDefinition : ScriptableObject
{
    [ContentKey] [SerializeField] private string m_Id;
    [ContentIndexValue] [SerializeField] private DamageType m_DamageType;
    [ContentIndexValue] [SerializeField] private int m_Damage;
    [SerializeField] private Loadable<Sprite> m_Icon;
}
```

Or choose them in the profile: select the type's entry under **Content Types**, then pick **Key** and **Values** from
the type's serialized fields. A choice in the profile overrides the attributes. Fields inside serializable structs and
classes can be chosen too.

- **Key:** one field per type, unique across every directory that ships the type. A string, a number, an enum, or a
  serializable struct; structs should implement `IEquatable<T>`, so lookups don't box (a check warns otherwise).
  Duplicate keys within a directory are build errors. Once a key has shipped, don't change it: saves refer to it.
- **Values:** any field Unity serializes, except asset references (which would load with the index), arrays, lists,
  and interface or abstract types.

Index columns are named after the field's property path, such as `m_Damage`, or `m_Stats.m_Damage` for a field inside
a struct. Keep the names in constants so queries don't repeat strings.

## IndexedContentLoader

`IndexedContentLoader<T>` reads the indexes of every registered directory as one:

```csharp
using var weapons = new IndexedContentLoader<WeaponDefinition>();

// By key, loading only that asset.
WeaponDefinition axe = weapons.Load("axe");
WeaponDefinition bow = await weapons.LoadAsync("bow");

// Queries over baked values load nothing.
List<ContentIndexEntry> fire = weapons.Where<DamageType>("m_DamageType", type => type == DamageType.Fire);
foreach (ContentIndexEntry entry in fire)
{
    Debug.Log($"{entry.GetValue<string>("m_Id")}: {entry.GetValue<int>("m_Damage")}");
}

// Load a query result, and release it when it's no longer shown.
WeaponDefinition first = weapons.Load(fire[0]);
weapons.Release(fire[0]);
```

- `All`, `Count`, `TryFind(key, out entry)` and `Where` (one or two columns) read the indexes only.
- `Load` and `LoadAsync` load an entry's asset, or return it if this loader already holds it. `Release` releases one;
  `ReleaseAll` and `Dispose` release everything the loader holds.
- When two directories have the same key, the one registered later wins, so a DLC or mod can replace base content,
  and a warning names both.
- `Changed` is raised when a directory comes or goes; entries found before may then be stale.

For lower-level access, `ContentIndex` offers typed columns: `index.GetColumn<int>("m_Damage")` and
`index.Where(column, predicate)` return a `ContentIndexSelection` of entry numbers without boxing or allocating per
entry. `IContentLoader.GetIndexes(type)` returns the indexes.

## In Play mode

With project content, the same indexes are built in memory from the project's assets on first use, and rebuilt when
those assets change, so code behaves as in a player without a content build. The generated index asset of a content
build is temporary: it's created under `Assets/` for the build and deleted afterwards, or the next time scripts
load if a build was interrupted.
