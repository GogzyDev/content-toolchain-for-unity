# Content profiles

A content profile is an asset that describes one content directory. Create one from **File > Content Profiles >
New**, or **Assets > Create > Content Toolchain > Content Profile**. The Content Profiles window lists every profile
in the project, with build buttons for the selected ones or all of them.

![A content profile](images/content-profile.png)

## Settings

| Setting | Default | What it does |
| --- | --- | --- |
| Build Name | The asset's name | The directory's name, used at runtime (`ContentDirectory.BuildName`) and as its folder name. It must be unique among the directories a player registers. |
| Output Path | `Builds/Content/{Platform}/{Name}` | Where the directory is built, relative to the project folder or absolute. Tokens: `{Platform}` (the build target), `{Name}` (the build name), `{Version}` (Player Settings' version), `{BuildProfile}` (the active build profile's name). The folder is emptied before a build only if it holds a previous content build. |
| Compression | LZ4 Runtime | How the files are compressed. LZ4 Runtime is fast to build and load. LZ4 is a little smaller and slower to build. LZMA is the smallest but very slow to load; a check warns about it. |
| Use Archive | On | For uncompressed directories, one archive file instead of loose files. Compressed directories are always one archive. |
| Write Type Trees | On | Writes type information with the data, so a directory still loads correctly after a content type's fields change. Off makes it smaller, but a player then has to match the content exactly, and Play mode can't load it. |

## Content types

The **Content Types** list holds the runtime ScriptableObject types the directory ships. Derived types are included,
and the most specific listed type decides how an asset is included:

- **Root:** each asset found is a content root. Roots load when their directory is registered, so every root, and what
  it references directly, is in memory while the directory is. Use it for things the game lists or needs all of:
  zones, game modes, settings.
- **Indexed:** the assets are not roots. The build generates a content index for the type instead, which loads with
  the directory, and each asset is loaded by key when needed. Use it for large collections: items, cards, dialogue.
  See [Content indexes](content-indexes.md).

Editor-only types (in an editor assembly or folder) can't load in a player and are refused. Entries are stored as the
script, so renaming the class keeps the profile working.

## Rules

**Include** rules find assets of the profile's types; the profile takes everything any of them finds. **Exclude** rules
take assets back out, even when an Include rule found them. Each rule can be narrowed to some of the profile's types
with **Only Types**.

| Rule | Takes |
| --- | --- |
| Everywhere | Every asset of the profile's types in the project. New profiles start with it. |
| Folders | Assets inside chosen folders, with or without subfolders. |
| Folder Pattern | Assets in every folder whose path matches a pattern, such as `**/Content` or `Assets/Levels/*/Data`. `*` stays within a folder, `**` crosses folders. |
| Asset List | Hand-picked assets. |
| Labels | Assets with any, or all, of chosen asset labels. |

A project can add its own rules; see [Extending](extending.md). The **Preview** section lists what the profile would
build, by type, with the rule that found each asset, and for Indexed types its key.

## Checks

Checks run in the inspector's status line, before every build, and from the command line. Errors stop a build;
warnings don't.

- **Each profile:** a build name that can't be a folder name, no content types, an empty or duplicate type entry, an
  editor-only type, no Include rules, rules that find nothing, an empty output path, LZMA compression, type trees off.
- **Indexed types:** a missing or unsupported key, duplicate keys, an unsupported value field.
- **Profiles shipped together** (all profiles in a content build, or those a player build links): two with the same
  build name or output folder, and an asset taken by two profiles.

Projects add their own checks, such as "every item has a display name"; see [Extending](extending.md).

## What ends up in a directory

The roots, the generated content indexes, and everything they reference: sprites, meshes, prefabs, assets behind
`Loadable<T>` references, and scenes behind `LoadableSceneId`, each loadable on its own. A directory is
self-contained. An asset referenced from two directories ships as two copies; before and after each build the
report lists such assets, with the root that pulls each one in. Reference shared assets through `Loadable<T>` from
one directory, or move them into the directory that needs them.

`Loadable` ids are global. A DLC's `Loadable` reference to an asset in the base game's directory loads the base
game's instance, not a copy, so it works only while the base game's directory is registered, and unregistering that
directory destroys the asset even while the DLC uses it.

Next to the directory, the build writes `ContentBuildInfo.json`: the build target, Unity version, package version,
whether type trees were written, and any metadata a build handler added. Registration reads it to refuse directories
that don't fit the player (see [Startup](startup.md#compatibility)).

## Building

- **Build** in a profile's inspector, **Build Selected** and **Build All** in the Content Profiles window build for the
  active build target.
- A player build builds the content linked to its build profile, for that profile's target (see
  [Player builds](player-builds.md)).
- Batchmode, CI and the Unity CLI: see [Automation](automation.md).
- From code: `ContentBuilder.Build(profile)` or `ContentBuilder.BuildAll()`, which return a `ContentBuildResult`.

Content builds keep a cache in `Library/BuildInstructions`, so rebuilding unchanged content is fast. Keep it; deleting
it only makes the next build slower.
