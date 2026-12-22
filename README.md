<h1 align="center">Content Toolchain for Unity</h1>

<p align="center">
  Build your Unity project's content into content directories, ship them with your players or on their own, and load
  content and scenes from them at runtime, with the same API in the editor and in a player.
</p>

<p align="center">
  <img alt="Unity 6.6+" src="https://img.shields.io/badge/unity-6.6%2B-blue">
  <a href="https://github.com/GogzyDev/content-toolchain-for-unity/blob/main/LICENSE.md"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-green"></a>
</p>

> **In development.** Nothing is released yet. The features below are the plan for 1.0; this page lists what works
> once it's released.

## Planned features

- **Content build profiles:** each profile builds one content directory from the content roots it selects: every
  asset of chosen types in chosen folders, or hand-picked assets. Checks catch problems before anything is built,
  such as two profiles shipping the same roots.
- **Builds with your players:** a player build profile builds the content that belongs to it and ships it inside the
  player, or builds it to upload separately, as DLC or a patch. Also from batchmode and CI.
- **One loader, editor and player:** find content roots by type and load objects and scenes by ID. In Play mode it
  reads the project directly, so no content build is needed to test; in a player it reads the registered content
  directories.
- **Handles, not guesswork:** every load returns a handle, and disposing it releases the object. Handles that are
  never released are reported.
- **Multiple platforms in mind:** content is built for the target platform and placed where that platform's player
  can read it.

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

## Requirements

Unity 6.6 or newer.

## License

MIT. See [LICENSE](LICENSE.md).

## Contributing

The package lives in `Packages/com.gogzydev.content-toolchain/`; the repository root is the Unity project used to
develop it. See [CONTRIBUTING](.github/CONTRIBUTING.md) for setup, layout and conventions.
