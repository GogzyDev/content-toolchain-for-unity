# Player builds

A player build profile links the content profiles that belong to it. The links live in the build profile's
**Content** section in **File > Build Profiles**; add it with **Add Settings > Content**.

![The Content section of a build profile](images/build-profile.png)

## Linking content

Each content profile is **Not Linked** or has one of these modes:

| Mode | What a player build does |
| --- | --- |
| Build and Include | Builds the content before the player and ships it inside the player. |
| Build | Builds the content before the player but doesn't ship it: DLC or patches you distribute separately. It's written to the profile's output path, laid out to upload as is. |
| Include | Ships the content's last build for the target without building it again. |

The section also has the player's **Runtime** settings: **Content Compatibility** and **Scan Folders**, which override
the project's (see [Startup](startup.md)), and **Build Content**, which builds the linked content without a player.

A content profile's inspector lists the players that link it. In build scripts, set links with `ContentPlayerLink`:

```csharp
ContentPlayerLink link = ContentPlayerLink.GetOrAdd(buildProfile);
link.SetMode(baseGame, ContentBuildMode.BuildAndInclude);
link.SetMode(dlc, ContentBuildMode.Build);
link.SetScanFolders(new[] { "{GameFolder}/DLC" });
```

If a future Unity version changes what the Content section relies on, the package logs one warning and you edit the
same links from each content profile's inspector instead.

## Building

Unity runs one build at a time, so the content builds right before the player, for the build profile's target:

- **The Build button** in the Build Profiles window (and Build And Run) builds the content first. The package chains
  to whatever build handler was there before it, so other packages' handlers keep working.
- **Build scripts** call `ContentPlayerBuild.BuildPlayer(options)` instead of `BuildPipeline.BuildPlayer`. It builds the
  active build profile's content, then the player, and returns both results.
- **Another package's build handler** can call `ContentPlayerBuild.BuildContentFor(buildProfile)` itself.
- **Batchmode and CI:** `ContentPlayerBuildCommandLine.Build`, see [Automation](automation.md).

A player build that links content but skipped the content step fails with a message saying how to fix it, so a player
never ships without its content.

Content is serialized with the scripts the editor has compiled, so it's built for the **active** build profile. To
build another profile's content in the editor, **Build Content** switches to it first (after asking) and builds once
its scripts have compiled.

Before building, every profile the player ships is checked together with the others, and duplicates are predicted:
assets that would ship in two directories, with the root that pulls each one in.

## What ships

Each included directory goes into the player's StreamingAssets, in `Content/<Build Name>` (the folder name is a
setting). Content directories you copied into `StreamingAssets/Content` yourself ship and register the same way.
The build also adds a small generated asset with the list of shipped directories and the runtime settings,
which the player preloads to start up; it never appears in your project. On Android the content stays inside the APK;
on the Web it's downloaded on the first visit (see [Platforms](platforms.md)).

## Code stripping

Managed code stripping removes types only content uses through `[SerializeReference]`, and such a field then loads as
null. Player builds add a link.xml that preserves the managed-reference types used by the content they ship or build,
so content works at every stripping level. Types reachable from plain serialized fields are kept by Unity already.
