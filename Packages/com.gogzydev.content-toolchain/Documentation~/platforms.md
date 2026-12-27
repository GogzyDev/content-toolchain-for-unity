# Platforms

The package is written for every platform Unity supports. A platform is listed as tested once a player built with the
package has loaded content on it.

| Platform | Status | Tested with |
| --- | --- | --- |
| Windows | Tested | Mono and IL2CPP |
| macOS | Tested | Mono and IL2CPP (Intel) |
| Linux | Tested | Mono and IL2CPP |
| Android | Tested | IL2CPP, APK |
| Web | Tested | IL2CPP, Firefox |
| iOS | Untested | |
| Consoles | Untested | |

If you use it on an untested platform, an
[issue](https://github.com/GogzyDev/content-toolchain-for-unity/issues) saying whether it worked is very welcome.

Content is always built for one build target, and a player refuses directories built for another (see
[Compatibility](startup.md#compatibility)). Build separate content for each platform; the default output path has a
`{Platform}` folder for that.

## Desktop

Shipped directories are read in place from the player's StreamingAssets. `{GameFolder}` is the folder holding the
executable on Windows and Linux, and the folder holding the `.app` on macOS, so a `{GameFolder}/DLC` scan folder sits
next to the game on every desktop platform.

## Android

Shipped directories are read in place from inside the APK; Unity stores them uncompressed there. The game folder is
the APK itself, so scan folders and DLC belong under `{PersistentData}`. Android App Bundles with Play Asset Delivery
are untested.

## Web

A browser can't read files from the player's server directly, so on the Web each shipped directory is downloaded at
startup, file by file, from the player's StreamingAssets into `Application.persistentDataPath` (the browser's
IndexedDB), and registered from there. Later visits reuse the copy unless the build changed.

- Upload the player's StreamingAssets folder with it, on the same server. Content Toolchain makes no other requests.
- The first visit waits for the download. `ContentDirectories.Progress` covers it, so show it, for example with
  **Startup Mode** set to Manual and a loading screen that calls `StartAsync`.
- Each file is held in memory while it downloads, so prefer several smaller content directories to one very large one.
- There are no scan folders on the Web. A DLC is a directory the game downloads into `persistentDataPath` itself, then
  registers with `ContentDirectories.Register`.

## iOS and consoles

Untested. iOS players should read shipped directories from the app bundle as desktop players do; the bundle is
read-only, so use `{PersistentData}` for content installed later. Console players should work like desktop ones,
within each platform's file system rules.
