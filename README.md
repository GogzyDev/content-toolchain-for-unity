<h1 align="center">Content Toolchain for Unity</h1>

<p align="center">
  Build your Unity project's content into content directories, ship them with your players or on their own, and load
  content and scenes from them at runtime, with the same API in the editor and in a player.
</p>

<p align="center">
  <img alt="Unity 6.6+" src="https://img.shields.io/badge/unity-6.6%2B-blue">
  <a href="https://github.com/GogzyDev/content-toolchain-for-unity/blob/main/LICENSE.md"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-green"></a>
</p>

<p align="center">
  <img alt="A content profile" src=".github/images/content_profile_ss.png" width="720">
</p>

## Features

- **Content build profiles:** each profile builds one content directory from the ScriptableObjects it selects: every
  asset of chosen types in chosen folders, with chosen labels, or hand-picked. Large collections are **indexed**:
  found and filtered by key and baked values without loading them, and loaded one by one.

  <img alt="A content profile's players and preview" src=".github/images/preview_ss.png" width="720">
- **Checks before every build:** profiles are checked on their own and together, so two profiles shipping the same
  assets, duplicate keys or a wrong setup stop the build with a message saying what to fix. Assets that would ship
  in two directories are found before anything is built.

  <img alt="The content build report" src=".github/images/report_ss.png" width="720">

- **Builds with your players:** link content profiles in a build profile's **Content** section, and the Build button
  builds them before the player and ships them inside it, or builds them to distribute separately, as DLC or a patch.
  Scan folders pick up content installed next to the game later. Also from batchmode and CI.

  <img alt="The Content section of a build profile" src=".github/images/build_profile_ss.png" width="720">

- **One loader, editor and player:** find content roots by type and load objects and scenes by ID. In Play mode it
  reads the project directly, so no content build is needed to test; switch to the built content in one click to
  test real directories without making a player.

  <img alt="The Play mode content menu" src=".github/images/widget_ss.png" width="400">

- **Safe at runtime:** a player refuses content built for another platform, Unity version or script layout, with a
  message instead of a crash, and a hook lets the game skip a DLC the player doesn't own before anything loads.
- **Extensible:** your own discovery rules, checks, build metadata and loaders, plus a Loaded Content window that
  shows what's loaded and which loader holds it, in Play mode and in a development player.

## Install

Unity 6.6 (6000.6) or newer.

- **OpenUPM:** `openupm add com.gogzydev.content-toolchain`
- **Git URL:** in **Window > Package Manager**, choose **+ > Install package from git URL** and enter
  `https://github.com/GogzyDev/content-toolchain-for-unity.git#upm`

Then import the **Getting Started** sample from the package's **Samples** tab: a small game with a base content
directory and a DLC, which shows the whole workflow in a few minutes.

## Documentation

The [manual and API reference](https://gogzydev.github.io/content-toolchain-for-unity/) cover profiles, indexes,
loading, startup, player builds, platforms and automation. The package also has an **Extending** sample and a
**GitHub Actions** workflow sample.

## Platforms

The package is written for every platform Unity supports. A platform is marked tested once a player built with the
package has loaded content on it; the others are untested, not excluded.

| Platform | Status | Tested with |
| --- | --- | --- |
| Windows | Tested | Mono and IL2CPP |
| macOS | Tested | Mono and IL2CPP (Intel) |
| Linux | Tested | Mono and IL2CPP |
| Android | Tested | IL2CPP, APK |
| Web | Tested | IL2CPP, Firefox |
| iOS | Untested | |
| Consoles | Untested | |

If you use it on an untested platform, an issue saying whether it worked is very welcome.

## Versioning

Content Toolchain follows [semantic versioning](https://semver.org) from 1.0. Within 1.x, updates don't break the
public API, content profiles, build profile links, the settings, or content directories already built: a player made
with a later 1.x registers directories built with an earlier one, as long as they fit the player otherwise.

## License

MIT. See [LICENSE](LICENSE.md).

## Contributing

The package lives in `Packages/com.gogzydev.content-toolchain/`; the repository root is the Unity project used to
develop it. See [CONTRIBUTING](.github/CONTRIBUTING.md) for setup, layout and conventions.
