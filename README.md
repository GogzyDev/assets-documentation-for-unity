# Assets Documentation for Unity

Write Markdown documentation for your Unity project's assets, folders, scenes and prefabs, and the objects inside
them, and read it in the editor where the asset is.

> **In development.** There is no release yet. This page describes what the package is being built to do.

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
- **Easy DocFX integration:** with [Easy DocFX](https://github.com/GogzyDev/easy-docfx-for-unity) installed, the
  asset pages become a section of your project's documentation site next to its API reference. They're exported
  before every site build, and links to your scripts lead to their API pages.

<img src="https://raw.githubusercontent.com/GogzyDev/assets-documentation-for-unity/main/.github/images/Markdown_reference_window_ss.png" alt="The Markdown Reference window" width="320">

## Requirements

Unity 6.6 or newer. No other packages; Easy DocFX is optional.

## License

MIT. See [LICENSE](LICENSE.md).

## Contributing

The package lives in `Packages/com.gogzydev.assets-documentation/`; the repository root is the Unity project used to
develop it. See [CONTRIBUTING](.github/CONTRIBUTING.md) for setup, layout and conventions.
