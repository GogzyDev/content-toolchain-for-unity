# Play mode and diagnostics

## Where Play mode takes content from

Each user chooses, in **Preferences > Content Toolchain** or the **Content** dropdown beside the Play buttons:

- **Project** (default): content comes straight from the project. Nothing needs building, and unsaved edits show.
  Startup is ready at once, `ContentDirectories.Register` does nothing, and content indexes are built in memory.
- **Built Content**: each chosen profile's last content build for the editor's platform is registered as in a player,
  through the same startup, checks and events. Use it to test real directories, DLC coming and going, and
  `Registering` handlers without making a player. Directories must be built with type trees.

**Profiles** chooses which profiles Play mode sees: all of them, or some, for example to test the base game without a
DLC. With built content, **Scan Folders** also registers the project's scan folders, with `{GameFolder}` as the project
folder.

If the dropdown isn't in the toolbar, enable **Content Toolchain/Play Mode Content** from the toolbar's ⋮ menu. The
choice applies when Play mode starts, so the dropdown is disabled while it runs.

## The build report

After each content build in the editor, the **Content Build Report** opens: the outcome, a table of the profiles built
with their roots, assets, size and time, every problem, and the assets that ship in more than one directory, with the
directories that hold them. The **Build Report** button in **File > Content Profiles** opens it again; it keeps the last build after a
restart. In code, `ContentBuilder.LastResult` holds the same information.

![The build report](images/build-report.png)

## Loaded Content

**Window > Analysis > Loaded Content** shows what's registered and loaded while the game runs:

- **Directories:** each registered directory with its roots and the objects loaded from it.
- **Loaders:** each live loader with the objects it holds and where it was created, and objects of Indexed types that
  no loader holds, which are usually leaks.

It works in Play mode and with a connected **development** player, picked from the window's toolbar, over Unity's
player connection. Release players contain none of it. With the Unity CLI, `unity command content loaded` prints the
same in Play mode.
