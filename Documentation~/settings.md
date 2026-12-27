# Settings

## Project Settings > Content Toolchain

Shared by the team, saved in `ProjectSettings/ContentToolchainSettings.asset`.

![Project Settings](images/project-settings.png)

| Setting | Default | What it does |
| --- | --- | --- |
| New Profile Folder | `Assets/Settings/Content Profiles` | Where **File > Content Profiles > New** creates profiles. Profiles work anywhere in the project. |
| StreamingAssets Folder | `Content` | The folder in a player's StreamingAssets that holds its shipped directories. |
| Startup Mode | Automatic | When a player registers its directories: before the first scene, or when the game calls `ContentDirectories.StartAsync` (see [Startup](startup.md)). |
| Content Compatibility | Strict | Whether directories that may not load correctly are refused (Strict) or registered with a warning (Lenient) (see [Compatibility](startup.md#compatibility)). |
| Scan Folders | None | Folders whose content directories a player registers at startup, after the shipped ones (see [Scan folders](startup.md#scan-folders)). |

A build profile's **Content** section can override **Content Compatibility** and **Scan Folders** for its players.

## Preferences > Content Toolchain

Per user, saved in the project's `UserSettings/` folder, so everyone chooses their own. The toolbar's **Content**
dropdown changes the same settings.

| Setting | Default | What it does |
| --- | --- | --- |
| Source | Project | Where Play mode takes content from: the project, or the last content builds (see [Play mode](play-mode.md)). |
| Profiles | All | Which profiles Play mode sees. |
| Scan Folders | Off | Built content only: also register the project's scan folders, with `{GameFolder}` as the project folder. |
