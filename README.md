<h1 align="center">Assets Documentation for Unity</h1>

<p align="center">
  Write Markdown documentation for your Unity project's assets, folders, scenes and prefabs, and the objects inside
  them, and read it in the editor where the asset is.
</p>

<p align="center">
  <a href="https://openupm.com/packages/com.gogzydev.assets-documentation/"><img alt="OpenUPM" src="https://img.shields.io/npm/v/com.gogzydev.assets-documentation?label=openupm&registry_uri=https://package.openupm.com"></a>
  <img alt="Unity 6.6+" src="https://img.shields.io/badge/unity-6.6%2B-blue">
  <a href="https://github.com/GogzyDev/assets-documentation-for-unity/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/GogzyDev/assets-documentation-for-unity/actions/workflows/ci.yml/badge.svg?branch=main"></a>
  <a href="https://github.com/GogzyDev/assets-documentation-for-unity/blob/main/LICENSE.md"><img alt="MIT license" src="https://img.shields.io/badge/license-MIT-green"></a>
</p>

<p align="center">
  <a href="https://gogzydev.github.io/assets-documentation-for-unity/"><b>Documentation</b></a> ·
  <a href="#install">Install</a> ·
  <a href="https://github.com/GogzyDev/assets-documentation-for-unity/blob/main/Packages/com.gogzydev.assets-documentation/CHANGELOG.md">Changelog</a>
</p>

## Read it without leaving the Inspector

A documented asset or object has a tinted **Documentation** row under the Inspector's header. Rest the pointer on it
and its page opens right there, with written text, links and generated sections, and no window to open. In
Preferences, choose whether it opens under the header or beside the Inspector, as here, and on hover or with a button.

<img src="https://raw.githubusercontent.com/GogzyDev/assets-documentation-for-unity/main/.github/images/Inspector_ss.png" alt="A documentation popup beside the Inspector of a prefab variant" width="720">

## Write it with a live preview

The edit window has Markdown on the left and the rendered page on the right, updated as you type. Drag assets, scene
objects or scripts into the text to link them, or press Ctrl+K to pick one. Links name their target, so they survive
renames and moves, and a broken one shows in red.

**Generated sections** are written for you from the object itself and kept in step with it: a prefab's components,
overrides and hierarchy, a ScriptableObject's fields with their tooltips, a texture's import settings, and more. Add
them per object, reorder them, and write your own in a few lines of C#.

<img src="https://raw.githubusercontent.com/GogzyDev/assets-documentation-for-unity/main/.github/images/Edit_window_ss.png" alt="The edit window: Markdown and generated section settings on the left, the rendered page on the right" width="900">

## See everything that's documented

**Project Documentation** lists every documented asset and object in a tree that mirrors the Project window, scenes
that aren't open included. Select an entry to read its page; double-click it to edit.

<img src="https://raw.githubusercontent.com/GogzyDev/assets-documentation-for-unity/main/.github/images/Documentation_window_ss.png" alt="The Project Documentation window: a tree of documented assets and the selected prefab's page" width="900">

## And more

- **Out of the way:** documentation lives in its own folder next to `Assets`. It never shows in the Project window
  and never makes Unity reimport an asset or reload a scene.
- **Markdown Reference:** every supported element, with its source and how it renders, ready to copy.
- **Export:** optionally write the documentation as Markdown pages for a documentation site, from the editor,
  batchmode or the Unity CLI.
- **Scripting and automation:** an API and events for your own editor tools, such as adding generated sections to
  everything newly documented; batchmode export and checks for CI; Unity CLI commands for scripts and agents.
- **Easy DocFX integration:** with [Easy DocFX](https://github.com/GogzyDev/easy-docfx-for-unity) installed, the
  asset pages become a section of your project's documentation site next to its API reference. They're exported
  before every site build, and links to your scripts lead to their API pages.

<img src="https://raw.githubusercontent.com/GogzyDev/assets-documentation-for-unity/main/.github/images/Markdown_reference_window_ss.png" alt="The Markdown Reference window" width="320">

## Install

From [OpenUPM](https://openupm.com/packages/com.gogzydev.assets-documentation/):

```
openupm add com.gogzydev.assets-documentation
```

Or in **Package Manager > + > Install package from git URL**:

```
https://github.com/GogzyDev/assets-documentation-for-unity.git#upm
```

Add `#<version>` instead of `#upm` to pin a release, such as `#1.0.0`.

## Get started

Select an asset and tick **Documentation** under the Inspector's header. To try it first, import the **Getting
Started** sample from the Package Manager and follow its README. The
[documentation](https://gogzydev.github.io/assets-documentation-for-unity/) covers editing, links, generated sections,
export, scripting, CI and troubleshooting.

## Requirements

Unity 6.6 or newer. No other packages; Easy DocFX is optional.

## License

MIT. See [LICENSE](LICENSE.md). The package includes Markdig; see
[Third Party Notices](Packages/com.gogzydev.assets-documentation/Third%20Party%20Notices.md).

## Contributing

The package lives in `Packages/com.gogzydev.assets-documentation/`; the repository root is the Unity project used to
develop it. See [CONTRIBUTING](.github/CONTRIBUTING.md) for setup, layout and conventions.
