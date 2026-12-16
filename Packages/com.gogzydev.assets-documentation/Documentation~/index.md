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

## Writing documentation

Documentation is [CommonMark](https://commonmark.org) Markdown with pipe tables: headings, paragraphs, emphasis,
inline code, links, lists, quotes, tables, code blocks, rules and line breaks.

Images load from the project only: use a project path such as `![Diagram](Assets/Docs/diagram.png)`. The editor
never downloads anything, so a web address shows the image's alt text instead.

### HTML

A subset of HTML works inside Markdown, with inline `style` attributes:

| Tags | Renders as |
| --- | --- |
| `b`, `strong`, `i`, `em`, `u`, `s`, `del`, `mark`, `sub`, `sup`, `small`, `code`, `a`, `span`, `br` | styled text |
| `img` | an image, with `width`, `height` and `alt` |
| `div`, `p` | a block; Markdown between `<div>` and `</div>` renders inside it |
| `details`, `summary` | a section that folds |

Supported in `style`:

- Every tag: `color`, `background-color`, `font-size`, `font-weight` and `font-style`.
- Text tags also: `text-decoration`.
- Blocks and images also: `text-align`, `margin`, `padding`, `width`, `height`, their `min-` and `max-` forms,
  `border`, `border-width`, `border-color`, `border-radius`, `opacity`, `display`, `flex-direction` and
  `white-space`.

Lengths are in `px`, `%`, `em`, `rem` or `pt`. Colours are hex values, `rgb()`, `rgba()`, `transparent`, or a colour
name Unity recognises, such as `red` or `orange`.

Anything else shows exactly as written, so nothing you write disappears silently: an unsupported tag shows as text,
and an unsupported style is ignored. To start a block tag such as `<div>`, put it on a line of its own.
