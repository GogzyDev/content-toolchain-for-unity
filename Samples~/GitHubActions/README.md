# GitHub Actions workflow

`content.yml` runs Content Toolchain in CI with [GameCI](https://game.ci):

1. **Check content**, on every pull request and push: `ContentBuildCommandLine.Check` runs every content check on every
   content profile, the same checks the profile inspector shows. Errors fail the job.
2. **Build the player**, on every push to `main` and by hand: GameCI activates a build profile, and
   `ContentPlayerBuildCommandLine.Build` builds the content linked to it, then the player. The player, with the
   content it ships, and the content built to ship separately are uploaded as artifacts.

## Use it

1. Copy `content.yml` to `.github/workflows/` in your repository.
2. Add the Unity license secrets GameCI needs (see GameCI's activation guide).
3. Commit a build profile for the player. The workflow builds the Getting Started sample's: create it with
   **Window > Content Toolchain > Samples > Getting Started Build Profile** (Linux). For your own game, create a build
   profile in **File > Build Profiles**, link your content in its **Content** section, and change the variables at the
   top of the workflow.

## Batchmode

The workflow calls the same entry points you can run yourself, with the project closed in the editor:

```
Unity -batchmode -nographics -projectPath . -executeMethod ContentToolchain.ContentBuildCommandLine.Check -logFile -
Unity -batchmode -nographics -projectPath . -executeMethod ContentToolchain.ContentBuildCommandLine.Build \
      -buildTarget Linux64 -contentProfiles SunkenShrine -logFile -
Unity -batchmode -nographics -projectPath . -activeBuildProfile "Assets/Settings/Build Profiles/Lanternfall Linux.asset" \
      -executeMethod ContentToolchain.ContentPlayerBuildCommandLine.Build -buildLocation build/Player/Lanternfall.x86_64 -logFile -
```

- **Check** checks content profiles without building; **Build** builds them for the active platform, for example a DLC
  update without a new player. `-contentProfiles <names>` picks some, by profile or build name, separated by commas
  or as separate arguments (GameCI's Windows runners split `A,B` into two); without it, every profile.
- **ContentPlayerBuildCommandLine.Build** builds the active build profile's content, then its player, at
  `-buildLocation` (required). Activate the profile with Unity's `-activeBuildProfile`, so scripts compile with its
  defines before the content is built.
- All three take `-warningsAsErrors`, which fails on warnings too. Unity exits with `0` when all is well, `1` when the
  build or check fails (the log says why), and `2` when the command line is wrong.

## Notes

- GameCI passes `customParameters` to Unity unquoted, split at spaces: use build names (`SunkenShrine`) rather than
  profile names with spaces, and paths without spaces. The build profile goes in `buildProfile`, which is quoted.
- Artifacts are zip files, which don't keep the executable bit: after downloading a Linux or macOS player, run
  `chmod +x` on its executable.
- Content builds keep a cache in `Library/`; the workflow caches `Library/` between runs, which also saves the import.
- In an editor that's open, the [Unity CLI](https://docs.unity.com/en-us/unity-cli/use-unity-cli) with the
  `com.unity.pipeline` package runs the same checks and builds: `unity command content check`,
  `unity command content build`, and `unity command content --help` for the rest.
