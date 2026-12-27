# Content Toolchain manual

Content Toolchain builds a Unity project's content into **content directories**, ships them with its players or on
their own, and loads content and scenes from them at runtime, with the same code in the editor and in a player. It is
built on Unity 6.6's content directories (`BuildPipeline.BuildContentDirectory` and `ContentLoadManager`).

## How it fits together

- A **content profile** describes one content directory: which ScriptableObject types it ships, the rules that find
  their assets, and where and how it's built. Each asset it takes is a **content root**, or, for an **Indexed** type,
  an entry in a **content index** that's queried and loaded by key.
- A **player build profile** links content profiles in its **Content** section. A player build then builds that
  content first, and either ships it inside the player or leaves it next to the build to distribute separately, as a
  DLC or a patch.
- At runtime, the player **registers** its shipped directories, and those it finds in **scan folders**, before the
  first scene loads. Game code reads roots and loads content through **loaders**, which follow directories as they
  come and go.
- In editor Play mode, content comes straight from the project, so nothing needs building to test. You can also use
  the last content build instead, to test real directories without making a player.

What a root references (sprites, prefabs, other assets through `Loadable<T>`, scenes through `LoadableSceneId`) is
built into the same directory and loaded with Unity's own APIs. Content Toolchain makes sure it's built, shipped and
loadable.

## Content directories, Addressables and Resources

- **Resources** ships everything in a `Resources` folder inside the player and loads by path. Nothing can be added
  after the player is built.
- **Addressables** builds asset bundles, loads by address or label, and can download content from a server. It has
  its own groups, catalogs and build steps.
- **Content directories** are Unity 6.6's newer format: a directory loads its roots when registered, and other objects
  load through `Loadable<T>` references and `LoadableSceneId`. Content Toolchain adds the profiles, player build
  integration, startup and loaders around them. Remote delivery is not part of it: a game that downloads a directory
  itself registers it from a local folder.

## Versioning

Content Toolchain follows [semantic versioning](https://semver.org) from 1.0. Within 1.x, updates don't break the
public API (everything in the [API reference](xref:ContentToolchain)), content profiles, build profile links, the
settings, or content directories already built: a player made with a later 1.x registers directories built with an
earlier one, as long as they fit the player otherwise (see [Compatibility](startup.md#compatibility)).

## Pages

- [Getting started](getting-started.md): install the package and ship your first content directory.
- [Content profiles](content-profiles.md): content types, discovery rules, checks and build settings.
- [Content indexes](content-indexes.md): load assets by key and query them without loading them.
- [Loading content](loading.md): loaders, `Loadable` references and scenes.
- [Startup and registration](startup.md): how a player finds its directories, scan folders, DLC and mods.
- [Player builds](player-builds.md): linking content to build profiles and what a player build does with it.
- [Play mode and diagnostics](play-mode.md): project or built content in Play mode, the build report and the Loaded
  Content window.
- [Platforms](platforms.md): what's tested, and what differs on Android and the Web.
- [Extending](extending.md): your own discovery rules, checks, build events and loaders.
- [Automation](automation.md): batchmode, CI and the Unity CLI.
- [Settings](settings.md): Project Settings and Preferences.
- [Troubleshooting](troubleshooting.md): common messages and what to do.

The [API reference](xref:ContentToolchain) documents every public type.
