# Assets Documentation manual

Assets Documentation lets you write Markdown documentation for assets, folders, scenes and prefabs, and the objects
inside them, and read it in the editor where the asset is. Exporting pages for a documentation site is optional.

The package is in development; this manual grows with it.

## Where documentation is stored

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

- Deleting an asset deletes its documentation.
- Moving a GameObject to another scene moves its documentation with it.
- Documentation of a GameObject you delete from a scene or a prefab stays until you remove orphaned documentation,
  so a prefab that fails to load, or a change you undo, never loses it.
