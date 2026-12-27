# Automation

## Batchmode

Run these with the project closed in the editor:

```
Unity -batchmode -nographics -projectPath . -executeMethod ContentToolchain.ContentBuildCommandLine.Check -logFile -
Unity -batchmode -nographics -projectPath . -executeMethod ContentToolchain.ContentBuildCommandLine.Build \
      -buildTarget Linux64 -contentProfiles Base DLC -logFile -
Unity -batchmode -nographics -projectPath . -activeBuildProfile "Assets/Settings/Build Profiles/Game Linux.asset" \
      -executeMethod ContentToolchain.ContentPlayerBuildCommandLine.Build -buildLocation Builds/Linux/Game.x86_64 -logFile -
```

| Entry point | What it does |
| --- | --- |
| `ContentBuildCommandLine.Check` | Runs every check on the content profiles, without building. |
| `ContentBuildCommandLine.Build` | Builds content profiles for the active build target, for example a DLC update without a new player. |
| `ContentPlayerBuildCommandLine.Build` | Builds the active build profile's linked content, then its player, at `-buildLocation` (required). |

| Option | What it does |
| --- | --- |
| `-contentProfiles <names>` | Check or build only these profiles, by profile or build name, separated by commas or as separate arguments. Without it, every profile. |
| `-cleanBuildCache` | Content build only: build without the content build cache. |
| `-warningsAsErrors` | Fail on warnings too. |
| `-buildLocation <path>` | The player's path, for the player build. |

Activate the player's build profile with Unity's `-activeBuildProfile`, so scripts compile with its defines before
content is built. Unity exits with `0` when all is well, `1` when the check or build fails (the log says why), and `2`
when the command line is wrong.

## CI

The **GitHub Actions Workflow** sample checks content on every pull request and builds a player with its content on
every push, with [GameCI](https://game.ci). Its README covers the setup. Content builds keep a cache in `Library/`, so
cache `Library/` between runs.

## Unity CLI

With the [Unity CLI](https://docs.unity.com/en-us/unity-cli/use-unity-cli) and the `com.unity.pipeline` package in the
project, these commands drive the open editor:

| Command | What it does |
| --- | --- |
| `unity command content profiles` | Lists the profiles: name, build name, path, output folder and content types. |
| `unity command content roots --profile <name>` | Shows what a profile would build and why each asset is in; `--excluded` shows what its exclude rules leave out. |
| `unity command content check` | Checks profiles (`--profiles`, `--warnings-as-errors`); one record per issue. |
| `unity command content build` | Builds profiles for the active build profile (`--profiles`, `--clean-build-cache`, `--warnings-as-errors`). |
| `unity command content status` | Shows the last content build. |
| `unity command content loaded` | In Play mode, the registered directories, what's loaded from them and which loader holds it. |

`unity command content <name> --help` lists each command's options. Player builds stay in batchmode.
