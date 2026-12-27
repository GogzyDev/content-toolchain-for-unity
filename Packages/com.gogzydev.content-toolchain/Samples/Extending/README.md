# Extending

Lanternfall Festivals shows how a project extends Content Toolchain with its own code. Two festivals, **Harvest** and
**Frostfall**, are content directories. The player owns Harvest; Frostfall is skipped until they buy it.

| Extension point | In the sample | What it shows |
| --- | --- | --- |
| A discovery rule | `Editor/FestivalRule.cs` | Takes the assets of one festival by what they say about themselves (`IFestivalContent`), not by folder: both festivals share `Content/`. |
| A content check | `Editor/FestivalPackCheck.cs` | Each festival profile ships exactly one Festival Pack (`CheckProfile`), and no two profiles ship the same festival (`CheckTogether`). Errors stop the build. |
| Build metadata | `Editor/FestivalMetadata.cs` | A `ContentBuildEvents.ProfileBuilding` handler writes `festival=<id>` into the directory's build info. |
| Skipping a directory | `Runtime/FestivalOwnership.cs` | A `ContentDirectories.Registering` handler skips a festival the player doesn't own, by that metadata, before anything is loaded from it. Buying it registers the directory. |
| A loader override | `Runtime/LimitedLanternLoader.cs` | An `IndexedContentLoader<T>` that keeps only the last three lanterns loaded, releasing the one used longest ago. |

## Try it

1. Open **Scenes/Festivals** and enter Play mode. Content comes straight from the project, so both festivals are there
   and nothing is skipped. Light a few lanterns: the fourth puts out the oldest.
2. Select the profiles in **Profiles/** and look at the **Include** list: each has one **Festival** rule. Its preview
   lists the festival's assets, picked from the shared folders. Change one rule's festival to the other one's id to see
   the check's error; change it back.
3. Build both profiles (**File > Content Profiles > Build All**). Open
   `Builds/Festivals/<Platform>/HarvestFestival/ContentBuildInfo.json`: its `Metadata` holds `festival: harvest`.
4. In the main toolbar's **Content** dropdown, choose **Built Content** and enter Play mode again. Frostfall is listed
   as skipped, and its lanterns aren't in the index. Click **Buy**: its directory is registered, and its lanterns
   appear.

In a player it works the same way: ship both profiles (**Build and Include** in a build profile's **Content**
section), or ship Harvest and put Frostfall in a scan folder. Either way, Frostfall is skipped at startup.

## Things worth knowing

- **Subscribe to `Registering` in `[OnCodeLoaded]`.** A player registers its shipped directories and scan folders
  before any scene loads, and before every `RuntimeInitializeOnLoadMethod` stage. `FestivalOwnership` subscribes in
  `[OnCodeLoaded]` and unsubscribes in `[OnCodeUnloading]`; the editor scripts do the same for build events.
- **Reset static state when Play mode ends.** With domain reload off, Play mode keeps static fields between sessions.
  `FestivalOwnership` forgets purchases in `[OnExitingPlayMode]`, so each session starts like a fresh player.
- **Metadata is for decisions before loading.** The build info is read before a directory is registered, so a game can
  check ownership, a game version or a mod's settings without loading anything. Keep the values short strings.
- **Rules, checks and handlers run in every profile.** Content Toolchain finds every rule and check class in the
  project. `FestivalPackCheck` and `FestivalMetadata` only act on profiles that ship festival content, so they leave
  your own profiles alone.
- **A rule only reads.** `FestivalRule` loads each candidate to read its festival, which is fine for a few hundred
  assets. For many more, read something cheaper, such as asset labels.
- **A loader override keeps the base behaviour.** `LimitedLanternLoader` calls the base `Load`, `LoadAsync` and
  `Release`, which do the loading and caching, and only decides when to release.

The sample uses UI Toolkit only, with no textures or materials, so it needs no packages. To remove it, delete its
folder and `Builds/Festivals/`.
