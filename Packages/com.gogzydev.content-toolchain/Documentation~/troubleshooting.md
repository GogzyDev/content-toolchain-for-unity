# Troubleshooting

Every message from Content Toolchain starts with "Content Toolchain:" and says how to fix the problem. The ones below
need more context.

## Loading

**"can't load synchronously yet … Await ContentDirectories.WaitUntilReadyAsync() first, or use LoadAsync."**
A blocking `Load` ran before startup finished, for example in an `Awake` on the Web, where shipped directories are
downloaded first, or in Manual startup mode before `StartAsync`. Await `WaitUntilReadyAsync` before loading.

**"couldn't load … It isn't in a registered content directory."**
The asset isn't in any registered directory: the profile that should take it doesn't (check its preview), its
directory isn't registered (check `ContentDirectories.Registered` or the Loaded Content window), or Play mode uses built
content that's older than the asset. Rebuild, or switch Play mode to project content.

**A field behind `[SerializeReference]` is null in a player.**
Code stripping removed its type. Player builds preserve the managed-reference types of the content they build and
ship. Content built separately, such as a mod built with another project, isn't seen by the player build: preserve its
types with `[Preserve]` or a link.xml.

**A root shows old data after an edit.**
Play mode is using built content. Switch to **Project** in the toolbar's **Content** dropdown, or rebuild.

## Registration

**"it was built for StandaloneWindows64, and this player, built for … Build it for …"**
Content is built for one build target. Build the profile for the player's platform; the default output path keeps
platforms apart with `{Platform}`.

**"it was built with Unity …, and this player runs …"**
Rebuild the content with the player's Unity version. During development, **Content Compatibility: Lenient** registers
it with a warning instead.

**"it was built without type trees, which the editor can't load."**
Turn **Write Type Trees** on in the profile to use the directory in Play mode, or use project content.

**"a directory named '…' is already registered"**
Two directories have the same build name. Build names must be unique among the directories a player registers: give
one profile another build name, or unregister the other directory first.

**"downloading '…' failed … Check that the player's StreamingAssets folder was uploaded with it."**
On the Web, upload the whole player folder, StreamingAssets included, to the same server.

**A DLC in a scan folder isn't found.**
The scan folder must hold the DLC's folder, the one with `ContentBuildInfo.json` in it, not the files inside it. Check
the scan folder's path for the platform: on macOS `{GameFolder}` is the folder holding the `.app`, and on Android it's
inside the APK, so use `{PersistentData}`.

## Building

**"asset(s) would ship in more than one content directory, as separate copies."**
An asset is referenced from roots in two directories, so each directory gets its own copy, and the game holds two in
memory. Move it into one directory and reference it with `Loadable<T>` from the other, or accept the copy.

**A player build fails because content wasn't built.**
A player build that links content ran without the content step: a build script called `BuildPipeline.BuildPlayer`
directly, or another package replaced the build handler. Use `ContentPlayerBuild.BuildPlayer`, or call
`ContentPlayerBuild.BuildContentFor` from your own handler.

**The Content section is missing from the Build Profiles window.**
The package logged a warning that it couldn't add the section to this Unity version. Edit the links from each content
profile's inspector instead; they're stored the same way.

