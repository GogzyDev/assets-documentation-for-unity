# Assets Documentation manual

Assets Documentation lets you write Markdown documentation for assets, folders, scenes and prefabs, and the objects
inside them, and read it in the editor where the asset is. Exporting pages for a documentation site is optional.

The package is in development; this manual grows with it.

## Documenting in the editor

Select an asset, a folder, or a GameObject in a scene or a prefab. Under the Inspector's header, tick
**Documentation** to document it: the edit window opens with the Markdown on the left and the rendered page on the
right, which updates as you type. Save with **Save** or Ctrl+S (Cmd+S on macOS); closing the window with unsaved
changes asks first.

A documented object's header row is tinted. Rest the pointer on it to read the documentation in a popup, or click
**Edit** to change it. Untick **Documentation** to remove it.

Components aren't documented on their own: document their GameObject instead. Objects in a scene that has never been
saved can't be documented yet; the row says so until you save the scene.

**Window > Assets Documentation > Project Documentation** lists everything documented, in a tree that mirrors the
Project window. Double-click an entry to edit it; right-click to select its object or remove its documentation.
**Remove Orphans** finds documentation whose object no longer exists and removes it after you confirm.

### Links

Link to things in the project with an ordinary Markdown link whose address names the target:

| Link to | Write | Clicking it |
| --- | --- | --- |
| an asset or folder | `[Crate](asset:<guid>)` | selects it |
| an object in a scene or prefab | `[Lid](asset:<guid>/<fileId>)` | selects it, opening its scene first if you agree |
| a type | `[Player](type:Game.Player)` | opens its script |
| a member | `[Jump](member:Game.Player.Jump)` | opens its script at the member |
| a file | `[Guide](file:Docs/guide.md)` | opens the file |

You rarely type these: drag assets, scene objects or scripts from the Project or Hierarchy window into the edit
window's text, or press **Ctrl+K** (Cmd+K on macOS) or click **Insert Link** to pick an asset, a type, a member or a
file. The pickers work from the keyboard: type to filter, use the arrow keys, press Enter to pick or Escape to go back
to the text. The link goes in at the caret, and selected text becomes its text; a dragged script links to its type.
Change the shortcut in **Edit > Shortcuts**, under Assets Documentation.

Links name their target, not a page, so they work in the editor before anything is exported, and keep working when
the target is renamed or moved. A link whose target was deleted shows in red, and the edit window lists it.

Type and member names are written as in DocFX: nested types joined with a dot, generic types with their number of
type parameters (``Pool`1``), constructors as `#ctor`. Overloads of a method share one link.

### Preferences

**Edit > Preferences > Assets Documentation** (Unity > Settings on macOS) sets, for you only:

- the tint of a documented object's header row,
- whether the popup opens when the pointer rests on the header (**Hover**) or with a **Docs** button,
- whether it opens under the header or beside the Inspector,
- how long the pointer rests before it opens, and how long it stays after the pointer leaves.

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

Line breaks follow standard Markdown, as on any documentation site: a single Enter joins the lines into one
paragraph, and a blank line starts a new paragraph; several blank lines count as one. To break a line inside a
paragraph, end it with a backslash `\` or write `<br>`. For extra space between paragraphs, put `<br>` on a line of
its own, with blank lines around it.

The **?** button in the edit window opens a Markdown reference: everything you can write, beside how it shows.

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
