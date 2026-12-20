# Content Toolchain

Build your Unity project's content into content directories, ship them with your players or on their own, and load
content and scenes from them at runtime, with the same API in the editor and in a player.

> **In development.** Nothing is released yet.

- **Content build profiles:** each profile builds one content directory from the content roots it selects, checked
  before anything is built.
- **Builds with your players:** content is built with the player builds it belongs to, and shipped inside them or
  separately, as DLC or a patch. Also from batchmode and CI.
- **One loader, editor and player:** find content roots by type and load objects and scenes by ID, straight from the
  project in Play mode and from content directories in a player.
- **Handles:** every load returns a handle; disposing it releases the object, and leaked handles are reported.

## Requirements

Unity 6.6 or newer.

## License

MIT. See [LICENSE](LICENSE.md).
