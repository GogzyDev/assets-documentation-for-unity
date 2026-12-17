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
Project window. Select an entry to read its page beside the tree; double-click it to edit it, or right-click to select its
object or remove its documentation. The buttons left of the search expand or collapse the whole tree, and the window
remembers what you fold.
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
file. The pickers work from the keyboard: type to filter, use the arrow keys, press Enter to pick or to open a submenu,
Left or Backspace to go back a level, and Escape to return to the text. The link goes in at the caret, and selected
text becomes its text; a dragged script links to its type.
Change the shortcut in **Edit > Shortcuts**, under Assets Documentation.

Links name their target, not a page, so they work in the editor before anything is exported, and keep working when
the target is renamed or moved. A link whose target was deleted shows in red, and the edit window lists it.

Type and member names are written as in DocFX: nested types joined with a dot, generic types with their number of
type parameters (``Pool`1``), constructors as `#ctor`. Overloads of a method share one link.

### Generated sections

Postprocessors add sections generated from the object itself, kept in step with it, under what you wrote. Add one in
the edit window's **Generated Sections** panel with **Add…**, which offers only those that apply to the object. Each
has its own settings; reorder or remove them with the buttons beside their names. Changes to postprocessors are part
of the window's unsaved changes, like the text: **Save** keeps both, and discarding drops both. While you edit, the
preview shows the changed sections, unless they come from a scene that isn't open.

Generated sections are cached, so pages show them at once without loading anything. A section is generated again only
when something it read changed: its object's asset, a prefab it comes from, a script or asset its postprocessor
reads, or its settings. Until then the page shows it as last generated, with a bar saying it's out of date; click
**Refresh** there or in the Inspector's Documentation row to generate it again. Refreshing an object in a scene that
isn't open loads the scene in the background, as saved. The cache is in `Library/`, so it never shows in version
control.

#### Built-in postprocessors

| Postprocessor | Applies to | Writes |
| --- | --- | --- |
| Components | GameObjects | The components on it, and optionally on its children. |
| Prefab | Prefabs and prefab instances | Its kind, its prefab or base prefabs, its overrides and the prefabs nested in it. |
| Hierarchy | GameObjects with children | Its children as a tree, to a chosen depth, linking those that are documented. |
| GameObject Settings | GameObjects | Its tag, layer, static flags and whether it's active. |
| Serialized Fields | ScriptableObjects, and GameObjects with a script of yours | A table of fields: type, tooltip and value. On a GameObject, choose the script in its settings. |
| Texture | Textures | Size, import settings and the format of each platform with its own settings. |
| Sprite | Sprites, and textures imported as sprites | Each sprite's rect, pivot and border, and the sprite atlas it's packed in. |
| Model | Models | Meshes with their vertex and triangle counts, materials, rig and animation clips. |
| Material | Materials | Shader, render queue, keywords and property values (by default only those changed from the shader's). |
| Audio Clip | Audio clips | Length, channels, frequency, and load and compression settings per platform. |
| Animation Clip | Animation clips | Length, frame rate, looping, events and animated properties. |
| Documented Objects | Scenes, prefabs and models | Links to the documented objects in it, with the first line of each. |
| Folder Contents | Folders | What's in it, grouped by kind, linking what's documented. |

Texture and Audio Clip show the import settings, not the result: the format in use and memory size depend on the
platform the editor is switched to.

#### Writing a postprocessor

Extend `DocumentationPostprocessor` in an editor assembly. Its serialized fields are its settings:

```csharp
using System;
using AssetsDocumentation;
using UnityEngine;

[Serializable]
public sealed class SpawnTablePostprocessor : DocumentationPostprocessor
{
    [SerializeField] private bool m_ShowWeights = true;

    public override string Description => "the enemies it spawns";

    public override bool AppliesTo(UnityEngine.Object target) => target is SpawnTable;

    public override string Generate(PostprocessContext context)
    {
        var table = (SpawnTable)context.Target;
        var text = new System.Text.StringBuilder("## Spawns\n\n");
        foreach (SpawnEntry entry in table.Entries)
        {
            context.DependsOnAsset(entry.Enemy);
            text.Append("- ").Append(context.Link(entry.Enemy));
            text.Append(m_ShowWeights ? $" ({entry.Weight})\n" : "\n");
        }

        return text.ToString();
    }
}
```

Override `DisplayName`, `Description` and `Icon` to change how it's listed in **Add…**; without an icon it shows a
script icon. Override `OnAdded(PostprocessContext context)` to fit a new postprocessor's settings to the object it's added to,
for example a heading named after `context.Target`; it runs once, when you pick it in **Add…**.

`Generate` returns Markdown. Declare everything it reads besides its target, or its section won't go out of date
when that changes:

| Declare | When the output reads | Goes out of date when |
| --- | --- | --- |
| `DependsOnAsset(asset)` | an asset's content or import settings | the asset changes |
| `DependsOnAssetPath(asset)` | only an asset's name or path | it's renamed, moved or deleted |
| `DependsOnType(type)` | a type's code: fields, attributes | its script or DLL changes |
| `DependsOnPrefabsIn(gameObject)` | objects under a GameObject | a prefab placed among them changes |
| `DependsOnDocumentation(asset)` | which objects of an asset are documented | one is documented, removed or renamed, or its first line changes |
| `DependsOnFolder(path, nested)` | the items of a folder | an item is added, removed or renamed |
| `DependsOnAssetsOfType(type)` | every asset of a type | one is added, removed or changed |
| `DependsOnProjectSettings(name)` | a file in `ProjectSettings/`, such as `TagManager` | the file changes |

The target's asset, the prefabs it comes from and the postprocessor's own script are always included, and so is the
Unity version. `context.Link` writes links to objects and types that work in the editor and in exported pages, and
declares what the link's text depends on: the linked asset's path, or the linked type's name. Rename a postprocessor class with `[MovedFrom]` so objects using it keep it; one
whose class no longer exists shows as missing, and its settings stay saved until you remove it.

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

Postprocessors added to objects of the asset are saved beside them in `postprocessors.asset`, a file in Unity's own
format.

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

The **?** button in the edit window opens a Markdown reference: everything you can write, beside how it shows. Search
it, jump to a section from its toolbar, and copy any example with **Copy**.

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
