# Getting Started

Lanternfall is a small menu over two content directories: the base game, **Lanternfall**, and a DLC, **The Sunken
Shrine**. It shows the whole workflow: content profiles, roots and indexes, `Loadable` references, scenes loaded by id,
the same code in Play mode and in a player, and a DLC that comes and goes.

## 1. Play it straight from the project

Open **Scenes/Lanternfall** and enter Play mode. Nothing needs building: in Play mode, content comes straight from the
project.

- **Zones** lists the zones, which are roots. **Enter** loads a zone's scene by its id; the zone scenes aren't in any
  scene list.
- **Armory** lists the weapons from an index. Filtering by damage type and sorting by damage read the index without
  loading any weapon; only the one you select is loaded, with its icon.
- **Satchel** lists the items, also roots. Their icons are `Loadable` references, loaded while the page is open.

## 2. Play it from built content

1. Build the two content profiles in **Profiles/**: select each and click **Build**, or use **Build All** in
   **File > Content Profiles**.
2. In the main toolbar's **Content** dropdown, choose **Built Content**. If you don't see the dropdown, enable
   **Content Toolchain/Play Mode Content** from the toolbar's ⋮ menu. **Preferences > Content Toolchain** has the same
   choice.
3. Enter Play mode again. The footer now lists the registered content directories. **Remove The Sunken Shrine** and
   **Add The Sunken Shrine** unregister and register the DLC, and every list follows.

## 3. Make a player

1. Open **Window > Content Toolchain > Samples > Getting Started Build Profile**, choose your platform and click
   **Create**. It creates a build profile named **Lanternfall** and your platform in
   **Assets/Settings/Build Profiles**. Its only scene is the boot scene, and its **Content** section, in
   **File > Build Profiles**, is already set:
   - **Lanternfall** is **Build and Include**: it's built before the player and ships inside it;
   - **Sunken Shrine** is **Build**: it's built with the player but doesn't ship, like a DLC you'd distribute
     separately;
   - the scan folder `{GameFolder}/DLC`: the player registers any content directory it finds there.

   The window sets these with `ContentPlayerLink`, the same as you would by hand or from your own build scripts.
2. Switch to the profile and build the player.
3. Start the player: it has the base game only. Then copy the DLC's folder, `Builds/Lanternfall/<Platform>/DLC/SunkenShrine`,
   into a `DLC` folder next to the player (on Windows and Linux next to the executable; on macOS next to the `.app`) and
   start it again: the Sunken Shrine appears.

## What's inside

| Folder | Content |
| --- | --- |
| `Runtime/` | `ItemDefinition`, `WeaponDefinition` and `ZoneDefinition`, the content types; `LanternfallMenu`, the menu; `ZoneScenes`, which loads a zone's scene by id; `LanternFlicker` and `ZoneBackdrop`, for the zones' looks. |
| `Editor/` | `GettingStartedBuildProfile`, the window that creates the sample's build profile and links its content. |
| `Profiles/` | **Lanternfall** and **Sunken Shrine**, the content profiles. Each lists the three content types, includes its folder in `Content/`, and builds into `Builds/Lanternfall/`. |
| `Content/` | The items, weapons and zones of each directory. |
| `Scenes/` | **Lanternfall**, the boot scene; `Zones/`, the zone scenes, which ship in the directory of the zone that refers to them. |
| `UI/`, `Art/` | The menu's layout, styles and theme, and the pictures and icons. |

Things worth a look:

- `WeaponDefinition` derives from `ItemDefinition`, but the profiles list weapons as **Indexed** and items as **Root**.
  The most specific type wins, so weapons go into the index and only the other items are roots.
- `WeaponDefinition` chooses its index key and values with `[ContentKey]` and `[ContentIndexValue]`. Select a weapon
  type entry in a profile to see them.
- `LanternfallMenu` waits for `ContentDirectories.WaitUntilReadyAsync()` before it creates its loaders, releases what it
  loads, and disposes its loaders when it's destroyed.
- `ZoneScenes` is the only place with editor-specific code: in Play mode with project content, Unity loads a scene
  outside the scene list only through `EditorSceneManager`.

The sample uses sprites and UI Toolkit only, with no materials of its own, so it needs no packages. It was tested with
the Universal Render Pipeline.

To remove the sample, delete its folder, the build profile it created and `Builds/Lanternfall/`.
