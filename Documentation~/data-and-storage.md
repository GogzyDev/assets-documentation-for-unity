# Data and storage

Assets Documentation runs inside the editor and needs no account or service. This page lists everything it stores,
and what it never does.

## Documentation

Documentation lives in the `AssetsDocumentation` folder at the root of your project, next to `Assets`. Commit it with
the project. Unity never imports it, so it doesn't show in the Project window, and writing documentation never
reimports an asset or asks you to reload a scene.

Each documented asset has a folder named by the asset's GUID, so documentation follows the asset when you rename or
move it. Inside it, `asset.md` documents the asset itself, and each documented object inside the asset (a GameObject
in a scene or a prefab) has a file named by its file ID. The files are Markdown with the object's name at the top:

```
---
name: Door
---
The door opens when the player has the key.
```

Postprocessors added to objects of the asset are saved beside them in `postprocessors.asset`, a file in Unity's own
format.

- Deleting an asset deletes its documentation.
- Moving a GameObject to another scene moves its documentation with it.
- Documentation of a GameObject you delete from a scene or a prefab stays until you remove orphaned documentation,
  so a prefab that fails to load, or a change you undo, never loses it.

## What stays compatible

From version 1.0, these formats change only in a new major version, so documentation written with one 1.x version
reads the same in every later 1.x version, and tools you build on them keep working:

- The `AssetsDocumentation` folder: a folder per asset GUID, `asset.md` and `<file ID>.md` files, and their format: a
  `name` line in the front matter, then the Markdown as written. Other front matter lines are kept as they are.
- The class names and setting names of the built-in postprocessors saved in `postprocessors.asset`.
- The link forms `asset:<GUID>`, `asset:<GUID>/<file ID>`, `type:<namespace>.<type>`, `member:<type>.<member>` and
  `file:<path from the project folder>`.
- The export's layout, its page front matter, the uids `asset.<GUID>` and `asset.<GUID>.<file ID>`, and
  `.assets-documentation-export.json`.
- The settings in `ProjectSettings/AssetsDocumentationSettings.asset`.
- The scripting API described in [Scripting](scripting.md), the `DocumentationCommandLine` methods and their exit codes,
  and the `assets-docs` commands and their options.

New settings, link forms, front matter lines, commands and API members can come in minor versions; files from an older
version stay valid. Caches in `Library/`, the last export's result and your preferences aren't part of this promise.

## Other files

- **Settings:** the export settings in `ProjectSettings/AssetsDocumentationSettings.asset`, shared with the team.
- **Caches:** generated sections and the last export's result in `Library/AssetsDocumentation/`, which Unity's
  `Library` folder keeps out of version control. Deleting it is safe; sections are generated again when needed.
- **Exports:** the pages in the output folder, with `.assets-documentation-export.json`, the list of files the export
  wrote.
- **Preferences:** the tint, popup and delay preferences in Unity's per-user EditorPrefs.

## Privacy

Assets Documentation makes no network requests and collects nothing about you or your project. Images load from the
project only. Clicking a web link in a page opens it in your browser, as clicking a link anywhere does. The exported
pages contain only the documentation the export settings include, and are published only if you publish them.

The package includes [Markdig](https://github.com/xoofx/markdig) (BSD-2-Clause) to read Markdown; see
`Third Party Notices.md` in the package.
