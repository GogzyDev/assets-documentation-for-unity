# Changelog

## [1.0.0](https://github.com/GogzyDev/assets-documentation-for-unity/compare/v0.1.0...v1.0.0) (2026-12-18)

First stable release. The scripting API (`Documentation`, `DocumentId`, `DocumentationEvents`,
`DocumentationExporter`, `DocumentationCommandLine` and their types), the Unity CLI commands and the stored formats
(documentation files, links, export layout and settings) are stable from here: 1.x versions add to them without
breaking them. New in this release: the scripting API and events, a documentation check for CI, more Unity CLI
commands, and built-in postprocessors that code can add.

### ⚠ BREAKING CHANGES

* ExportCommandLine is now DocumentationCommandLine; ExportReport is now ExportResult.

### Features

* add a scripting API, events, a documentation check and more CLI commands ([022bc02](https://github.com/GogzyDev/assets-documentation-for-unity/commit/022bc026b21ca42872353e81a74bae4688e76b9c))
* make the built-in postprocessors public ([9b50a4c](https://github.com/GogzyDev/assets-documentation-for-unity/commit/9b50a4ca1329db1684f7cc3eef0c66495f0a1347))

## [0.1.0](https://github.com/GogzyDev/assets-documentation-for-unity/releases/tag/0.1.0) (2026-12-18)

Initial release: write Markdown documentation for assets, folders, scenes, prefabs and the objects inside them, read it
in the Inspector, generate sections from the objects themselves, and optionally export it as pages for a documentation
site, with Easy DocFX integration. See the [documentation](https://gogzydev.github.io/assets-documentation-for-unity/)
for the features.
