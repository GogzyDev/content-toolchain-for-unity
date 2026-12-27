# Startup and registration

A content directory must be **registered** before anything loads from it. A player registers its directories at
startup by itself; game code registers more later (DLC installed after the game, patches, mods) and unregisters them.
`ContentDirectories` is the API for all of it.

## Startup

When a player starts, it registers, in order:

1. The directories shipped inside it, in the order its build profile lists them.
2. The directories in its **scan folders**: each folder's subfolders that hold a content build, alphabetically, folder
   by folder.

The **Startup Mode** setting ([Settings](settings.md)) decides when:

- **Automatic** (default): as early as possible, before the first scene's `Awake`.
- **Manual**: when the game calls `await ContentDirectories.StartAsync()`, for example after a splash, download or
  consent screen. `IsWaitingForStart` is true until then.

Either way, `await ContentDirectories.WaitUntilReadyAsync()` returns once startup is done, and code written for one mode
works in the other. While it runs, `Progress` goes from 0 to 1 (on the Web it includes the download), and afterwards
`Errors` lists anything that went wrong.

- A shipped directory that fails is an **error**: it's logged and listed in `Errors`, and the others still register.
- A scanned directory that's incompatible or has a build name already registered is a **warning** and is skipped, so
  one broken mod doesn't stop the game.

In editor Play mode with project content, startup is ready at once and registers nothing; with built content it runs
as in a player (see [Play mode](play-mode.md)).

## Scan folders

Scan folders are where a game looks for content installed next to it: DLC, expansions, mods. Set them in
**Project Settings > Content Toolchain**, or per player in its build profile's **Content** section. Each entry is a
folder path with these tokens:

| Token | Means |
| --- | --- |
| `{GameFolder}` | The folder holding the player: next to the executable on Windows and Linux, next to the `.app` on macOS. |
| `{PersistentData}` | `Application.persistentDataPath`, a writable folder on every platform. |

Absolute paths work too. Missing folders are skipped without a message, so a game can list a `DLC` folder that only
some players have. On Android and iOS the game folder is inside the app package and read-only, so use
`{PersistentData}` there; on the Web there's nothing to scan. Player builds warn about such folders, and so does the
Content section of the active build profile.

## Registering at runtime

```csharp
// A directory the game downloaded or installed.
ContentDirectory dlc = ContentDirectories.Register(Path.Combine(Application.persistentDataPath, "DLC", "SunkenShrine"));

// Every directory inside a folder, each reported on its own.
foreach (ContentRegistration registration in ContentDirectories.RegisterAll(modsFolder))
{
    if (!registration.Succeeded)
    {
        Debug.LogWarning(registration.Error ?? registration.SkipReason);
    }
}

// Later.
ContentDirectories.Unregister(dlc);
```

- `Register` takes the folder a content build wrote: the one holding `ContentBuildInfo.json`. It throws
  `ContentDirectoryException` with the reason when the folder isn't a content build, doesn't fit the player, or its
  build name is already registered, and returns null when a `Registering` handler skipped it.
- `Unregister` makes the loaders release what they loaded from the directory, and destroys its objects at once.
  Release your own `Loadable` references to its content first, and stop using objects from it.
- `Registered` lists the registered directories, `Find(buildName)` finds one, and `Added` and `Removed` are raised as
  they come and go. The loaders follow these events by themselves.
- Register from the first scene on, on the main thread, not from code-loading callbacks: startup must have run first.

## Skipping a directory

`ContentDirectories.Registering` is raised before each directory is registered, at startup and at runtime, once it's
known to be a compatible content build. A handler reads its build info and calls `Skip` to leave it out: a DLC the
player doesn't own, a mod they turned off, content made for another game version.

```csharp
[OnCodeLoaded]
private static void Subscribe() => ContentDirectories.Registering += OnRegistering;

[OnCodeUnloading]
private static void Unsubscribe() => ContentDirectories.Registering -= OnRegistering;

private static void OnRegistering(DirectoryRegisteringEventArgs args)
{
    if (args.Info.Metadata.TryGetValue("dlc", out string id) && !Ownership.Owns(id))
    {
        args.Skip($"the player doesn't own '{id}'");
    }
}
```

In Automatic mode a player registers its directories before any scene loads and before every
`RuntimeInitializeOnLoadMethod` stage, so subscribe in an `[OnCodeLoaded]` method, as above. In the editor, Play mode
may keep static state between sessions (Enter Play Mode Options with domain reload off), so reset what a handler
remembers in an `[OnExitingPlayMode]` method. The metadata is written
at build time by a `ContentBuildEvents.ProfileBuilding` handler (see [Extending](extending.md)). The Extending sample
shows the whole flow.

## Compatibility

A directory built for another player can fail in confusing ways: no roots, wrong shaders, corrupted data, a crash. So
registration compares each directory's build info with the player and refuses a mismatch, saying why:

- **Always refused:** another build target, or a build info format this package version can't read. In the editor, a
  directory built without type trees.
- **Refused in Strict mode, a warning in Lenient mode:** another Unity version, or, for a directory built without type
  trees, content types whose serialized fields changed since.

**Content Compatibility** is Strict by default. Lenient suits development, when rebuilding content for every test
player costs more than an occasional broken load; set it per build profile in its **Content** section. Directories
built with type trees (the default) cope with changed fields either way.
