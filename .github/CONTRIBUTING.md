# Contributing to Content Toolchain for Unity

Thanks for your interest in improving Content Toolchain. This guide covers how to set up the project, how it's
organised, and the conventions pull requests should follow.

## Prerequisites

- Unity 6.6 (6000.6.x) with **Linux Build Support (IL2CPP)**, or the build support for your own desktop platform, to
  make test players
- Git
- Optional: the [Unity CLI](https://docs.unity.com/en-us/unity-cli/use-unity-cli), to drive the open Editor from a
  terminal (the project includes the `com.unity.pipeline` package for this)

## Getting started

1. Fork and clone the repository.
2. Open the repository root as a project in Unity 6.6.

## Repository layout

The repository root is a Unity project used for development. Only the package folder ships; at release, CI copies it
onto the `upm` branch.

```
Packages/com.gogzydev.content-toolchain/   the package
  Runtime/                                 ContentToolchain assembly: loading content and scenes, in the editor and in players
  Editor/                                  ContentToolchain.Editor assembly: content build profiles, building, player builds, editor UI
  Tests/Editor/                            ContentToolchain.Editor.Tests (EditMode tests)
  Tests/Runtime/                           ContentToolchain.Tests (PlayMode tests, in the editor and in players)
  Documentation~/                          user documentation, shipped with the package
  Samples/                                 becomes Samples~ in releases; keep the name Samples here
Assets/                                    fixtures and test content used by tests and test players
Builds/                                    player and content builds (not committed)
Tooling/                                   the documentation site's home page and the release script
.github/                                   this guide, images and workflows
```

The documentation site is built with [Easy DocFX](https://github.com/GogzyDev/easy-docfx-for-unity), part of the
development project only. Its **Package** profile (`ProjectSettings/EasyDocFXSettings.asset`) builds the manual in
`Documentation~` and the API of both assemblies, with `Tooling/site/index.md` as the home page: **Tools >
Documentation > Generate and Open**. Images for the manual go in `Documentation~/images`; the README's go
in `.github/images`.

## Design rules

- The runtime assembly is about loading. Everything that selects, builds or ships content is editor-only, so players
  carry no build code.
- The same loader API works in Play mode, straight from the project with no content build, and in a player, from
  content directories. Code that uses it doesn't need to know which.
- The runtime works with Mono and IL2CPP, with managed code stripping on. Anything found by reflection is preserved
  explicitly.
- The package is written with every platform in mind, but a platform is listed as tested only after a player built
  with the package has loaded content on it; the others are listed as untested. Code that can't be tested on a
  platform yet says so in a comment.
- Play mode works with domain reload off (the project enters Play mode that way): static state that a session changes
  is reset when it ends or begins, in the package and in the samples.
- The Unity CLI commands and `com.unity.pipeline` are optional: code that uses them lives in its own assembly, which
  compiles only when the package is installed (a `versionDefines` symbol in its `defineConstraints`).
- Every behaviour beyond the basics is an optional setting with a sensible default.
- No dependencies beyond Unity's built-in modules. The minimum Unity version is 6000.6.

## Building and testing

Unity tests: use the Test Runner window, or batchmode with the project closed:

```
<Unity> -batchmode -nographics -projectPath . -runTests -testPlatform EditMode \
        -testResults Temp/TestResults-EditMode.xml -logFile -
<Unity> -batchmode -nographics -projectPath . -runTests -testPlatform PlayMode \
        -testResults Temp/TestResults-PlayMode.xml -logFile -
```

Where tests go: editor behaviour (profiles, validation, builds) in `ContentToolchain.Editor.Tests`; loading in
`ContentToolchain.Tests`, which must not reference editor code, so it can also run inside a player. Prefer tests that
build and load the fixtures in `Assets/` and check the result through the public behaviour, over tests of private
details.

## Player builds

Unlike most package projects, this one makes player builds: content directories only prove themselves in a player.

- Builds go into `Builds/`, which is ignored. Never commit build output.
- The Linux toolchain packages (`com.unity.sdk.linux-x86_64`, `com.unity.toolchain.linux-x86_64-linux`) are part of
  the project on purpose: IL2CPP builds on Linux need them.
- Build profiles and player settings for test players are committed. Don't commit other changes to them that a build
  made on its own.

## Code style

`.editorconfig` holds the formatting and naming rules; most IDEs apply it automatically. In short:

- Fields: `m_Name` for instance, `s_Name` for static, `k_Name` for private constants, `UPPER_SNAKE` for other
  constants, `PascalCase` for public fields. Braces on their own line, always used.
- `var` only when the type is written on the same line.
- Code that runs when scripts load or unload uses Unity's code lifecycle attributes (`[OnCodeLoaded]`,
  `[OnCodeUnloading]`, …) on `partial` types, never `[InitializeOnLoad]`, `[RuntimeInitializeOnLoadMethod]` or
  `AssemblyReloadEvents`: those go away with CoreCLR. An `[OnCodeUnloading]` method removes every callback its type
  added.
- Package code uses block-scoped namespaces (Unity's C# has no file-scoped ones). The root namespace is
  `ContentToolchain`, also in the editor assembly: a namespace ending in `.Editor` hides `UnityEditor.Editor`.
- Types are `internal` and classes `sealed` unless they're meant to be used or extended from outside.
- Editor UI uses UI Toolkit. Styling goes in `.uss` files; code only names classes and toggles `display` for state.
- Every type gets a `<summary>` that says why it exists, not only what it does. Messages say what went wrong and how
  to fix it.

## Unity file rules

- Every file and folder under `Assets/` and `Packages/` (except folders ending in `~`) needs the `.meta` file Unity
  generates. Commit `.meta` files together with their assets, and move or delete them together. Never write GUIDs by
  hand.
- Don't commit changes to `ProjectSettings/` unless your change needs them.

## Commits and pull requests

- Use [Conventional Commits](https://www.conventionalcommits.org/): `feat:`, `fix:`, `docs:`, `test:`, `refactor:`,
  `chore:`, `ci:`; add `!` for breaking changes. Versions and the changelog are generated from commit messages.
- Give a pull request a Conventional Commit title: a squash merge uses it as the commit subject.
- Keep pull requests focused. Include tests, and update `Documentation~/` when user-visible behaviour changes.
- Open an issue first for larger changes or new dependencies.
- Releases, tags and the `upm` branch are handled by CI only.

## Releasing

Maintainers release by starting **Actions > Release** on `main`; it refuses a commit whose CI didn't pass.

1. semantic-release picks the version from the Conventional Commits since the last `v*` tag, updates `package.json`
   and `CHANGELOG.md` on `main`, and tags `v<version>`.
2. `Tooling/release/upm.sh` commits the package to the root of the `upm` branch (`Samples` renamed to `Samples~`, no
   tests), tags it `<version>` for OpenUPM and git URLs, and creates the GitHub Release from the changelog.
3. The Documentation workflow builds the documentation site and publishes it to GitHub Pages.

Pushes go over SSH with the `RELEASE_DEPLOY_KEY` deploy key. Version tags can't be moved or deleted.

## License

By contributing, you agree that your contributions are licensed under the repository's MIT license.
