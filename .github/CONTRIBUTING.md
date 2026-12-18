# Contributing to Assets Documentation for Unity

Thanks for your interest in improving Assets Documentation. This guide covers how to set up the project, how it's
organised, and the conventions pull requests should follow.

## Prerequisites

- Unity 6.6 (6000.6.x)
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
Packages/com.gogzydev.assets-documentation/   the package
  Editor/                                     AssetsDocumentation.Editor assembly (the package's editor code)
  Tests/Editor/                               AssetsDocumentation.Editor.Tests (EditMode tests)
  Documentation~/                             user documentation, shipped with the package
  Samples/                                    becomes Samples~ in releases; keep the name Samples here
Assets/TestFixtures/                          documented assets, scenes, prefabs and pages used by tests
Assets/TestFixtures/Showcase/                 a small documented sample game, for trying features and screenshots
.github/workflows/                            CI, release and docs workflows
```

The Easy DocFX profiles in `ProjectSettings/EasyDocFXSettings.asset` build two sites: **Showcase** (the exported
asset pages of the fixtures, with their API) and **Package** (this package's manual and API; its home page is
`Tooling/site/index.md`).

The Getting Started sample keeps its documentation in `Samples/GettingStarted/Pages~`, not in `AssetsDocumentation/`.
To change it, choose **Window > Assets Documentation > Samples > Set Up Getting Started**, edit the pages in the
editor, then move the sample's folders from `AssetsDocumentation/` back into `Pages~`.

## Design rules

- The package is editor-only. It adds nothing to player builds.
- Documentation never shows in the Project window and never makes Unity reimport an asset or reload a scene.
- Everything works in the editor without an export; exporting pages for a documentation site is optional.
- Easy DocFX is optional. Code that uses it lives in its own assembly, which compiles only when Easy DocFX is installed
  (a `versionDefines` symbol in its `defineConstraints`), and uses only Easy DocFX's public API. The same goes for the
  Unity CLI commands and `com.unity.pipeline`, which is never a package dependency.
- Every behaviour beyond the basics is an optional setting with a sensible default.
- The minimum Unity version is 6000.6.

## Building and testing

Unity EditMode tests: use the Test Runner window, or batchmode with the project closed:

```
<Unity> -batchmode -nographics -projectPath . -runTests -testPlatform EditMode \
        -testResults Temp/TestResults.xml -logFile -
```

Where tests go: `AssetsDocumentation.Editor.Tests`. Prefer tests that document the fixtures in `Assets/TestFixtures/`
and check the result through the public behaviour, over tests of private details.

## Code style

`.editorconfig` holds the formatting and naming rules; most IDEs apply it automatically. In short:

- Fields: `m_Name` for instance, `s_Name` for static, `k_Name` for private constants, `UPPER_SNAKE` for other
  constants, `PascalCase` for public fields. Braces on their own line, always used.
- `var` only when the type is written on the same line.
- Code that runs when scripts load or unload uses Unity's code lifecycle attributes (`[OnCodeLoaded]`,
  `[OnCodeUnloading]`, …) on `partial` types, never `[InitializeOnLoad]` or `AssemblyReloadEvents`: those go away
  with CoreCLR. An `[OnCodeUnloading]` method removes every editor callback its type added.
- Package code uses block-scoped namespaces (Unity's C# has no file-scoped ones). The root namespace is
  `AssetsDocumentation`, also in the editor assembly: a namespace ending in `.Editor` hides `UnityEditor.Editor`.
- Types are `internal` and classes `sealed` unless they're meant to be used or extended from outside.
- Editor UI uses UI Toolkit. Styling goes in `.uss` files; code only names classes and toggles `display` for state.
- Every type gets a `<summary>` that says why it exists, not only what it does. Messages say what went wrong and how
  to fix it.

## Unity file rules

- Every file and folder under `Assets/` and `Packages/` (except folders ending in `~`) needs the `.meta` file Unity
  generates. Commit `.meta` files together with their assets, and move or delete them together. Never write GUIDs by
  hand.
- Don't commit changes to `ProjectSettings/` unless your change needs them.
- The project makes no player builds, so it has no platform toolchain packages. On Linux, Unity adds
  `com.unity.sdk.linux-x86_64` and `com.unity.toolchain.linux-x86_64-linux` on its own unless you untick
  **Project Settings > Toolchain Management > Install toolchain package automatically** (a per-user setting) or set
  `UNITY_DISABLE_LINUX_AUTO_TOOLCHAIN_INSTALLATION`. Don't commit them.

## Commits and pull requests

- Use [Conventional Commits](https://www.conventionalcommits.org/): `feat:`, `fix:`, `docs:`, `test:`, `refactor:`,
  `chore:`, `ci:`; add `!` for breaking changes. Versions and the changelog are generated from commit messages.
- Changes reach `main` only through pull requests that pass CI. Give the pull request a Conventional Commit title: a
  squash merge uses it as the commit subject.
- Keep pull requests focused. Include tests, and update `Documentation~/` when user-visible behaviour changes.
- Open an issue first for larger changes or new dependencies.
- Releases, tags and the `upm` branch are handled by CI only.

## Releasing

Maintainers release by starting **Actions > Release** on `main`; it refuses a commit whose CI didn't pass.

1. semantic-release picks the version from the Conventional Commits since the last `v*` tag, updates `package.json`
   and `CHANGELOG.md` on `main`, and tags `v<version>`.
2. `Tooling/release/upm.sh` commits the package to the root of the `upm` branch (`Samples` renamed to `Samples~`, no
   tests), tags it `<version>` for OpenUPM and git URLs, and creates the GitHub Release from the changelog.
3. The Documentation workflow builds the site from the Easy DocFX **Package** profile and publishes it to GitHub
   Pages. It can also be run on its own.

Pushes go over SSH with the `RELEASE_DEPLOY_KEY` deploy key. Version tags can't be moved or deleted.

## License

By contributing, you agree that your contributions are licensed under the repository's MIT license.
