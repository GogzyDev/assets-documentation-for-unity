# Assets Documentation manual

Assets Documentation lets you write Markdown documentation for assets, folders, scenes and prefabs, and the objects
inside them, and read it in the editor where the asset is. Exporting pages for a documentation site is optional.

The package is in development; this manual grows with it.

To try it on a small documented level, import the **Getting Started** sample from the package's **Samples** tab in the
Package Manager. It asks whether to copy its documentation into your project; its README walks you through the rest.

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
| a type | `[Player](type:Game.Player)` | opens its script, or its API page with Easy DocFX |
| a member | `[Jump](member:Game.Player.Jump)` | opens its script at the member, or its API page with Easy DocFX |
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

## Exporting pages

Export is optional: it writes the documentation as Markdown pages for a documentation site, such as one built with
DocFX, Easy DocFX or any site that reads Markdown. Set it up in **Project Settings > Assets Documentation**, which is
saved in `ProjectSettings/` and shared with the team, and press **Export** there or choose **Window > Assets
Documentation > Export Documentation**.

Each documented object gets a page, in folders that mirror the project, without the leading `Assets/`:

```
Docs/Assets/
  index.md                      a list of what's below, unless the Assets folder is documented
  Prefabs/
    index.md                    the Prefabs folder's documentation, or a list of what's in it
    Barrel.md                   Barrel.prefab
    Player/
      index.md                  Player.prefab, which has documented objects inside it
      Hand.md                   the Hand GameObject in Player.prefab
  media/                        copies of images and files the pages link to
```

An asset's file extension is kept only when two names would clash, such as `Crate.prefab.md` beside `Crate.obj.md`.
Every page starts with front matter holding its `title`, and a `uid` for DocFX. Before writing, the export refreshes
generated sections that are out of date.

| Setting | What it does |
| --- | --- |
| Output Folder | Where pages go, relative to the project; `Docs/Assets` by default. Not inside `Assets/` or another of the project's own folders. |
| Include Folders, Exclude Folders | Which project folders' documentation is exported; empty includes everything. |
| Asset Links | Links to assets, objects and files as a **Relative Path** to their page, which works on any Markdown site, or as a DocFX **Xref** to the page's uid. |
| Code Links | Links to types and members as a DocFX **Xref** to their API page (the uids DocFX and Easy DocFX use), a **URL Pattern** such as `https://example.com/api/{name}.html`, or **Plain Text**. |
| Project Files | Images and file links that point at project files are **Copied** into `media/`, or **Linked to the Original** file, for a site that can reach the project. |
| Name Headings | Starts each page with its object's name as a heading, unless the page already starts with one. |
| Sub Object Pages | Gives documented objects inside assets their own pages; off, only assets and folders are exported. |
| Skip Empty Pages | Leaves out pages with neither written nor generated content. |
| Folder Index Depth | How many folder levels get a list page when the folder isn't documented; 0 is every level. |
| Write toc.yml | Writes a DocFX table of contents. Leave it off with Easy DocFX, whose Folder section builds one from the folders. |

A link whose target has no page, because it isn't documented, is excluded or was deleted, is written as its text, and
the **Export Report** lists it. Double-click a problem in the report to edit the page it's on.

The output folder can hold your own pages too. The export remembers which files it wrote, in
`.assets-documentation-export.json`, and only ever replaces or deletes those; it rewrites only files whose content
changed. Nothing is written until every page is built, so an export that fails leaves the previous one as it was.

### Exporting from the command line

In CI or a script, with Unity in batchmode (the project must not be open in an editor):

```
Unity -batchmode -nographics -projectPath <project> -executeMethod AssetsDocumentation.ExportCommandLine.Export -logFile -
```

`-outputFolder <folder>` writes somewhere other than the settings' folder, and `-warningsAsErrors` fails the export on
warnings, such as links without a page. Unity exits with `0` when the pages are written, `1` when the export fails or
has errors, and `2` when the command line is wrong.

With the [Unity CLI](https://docs.unity.com/en-us/unity-cli/use-unity-cli) and the `com.unity.pipeline` package, an
open editor runs `unity command assets-docs export` (with `--output-path` and `--warnings-as-errors`),
`unity command assets-docs status` for the last result, and `unity command assets-docs orphans` to list documentation
whose object no longer exists, or `--remove` it.

### With Easy DocFX

When [Easy DocFX](https://github.com/GogzyDev/easy-docfx-for-unity) is installed, the two packages work together
through the output folder, which you set in both:

1. In **Project Settings > Easy DocFX**, add a **Folder** section to a profile, with the export's output folder
   (`Docs/Assets` by default). The section builds the table of contents from the folders and names each group after
   its `index.md`, so leave **Write toc.yml** off.
2. Every time Easy DocFX builds that profile, from the editor, batchmode or the Unity CLI, the export runs first, so
   the site always shows the current pages. If the export fails or has errors, the site isn't built, rather than
   being built with stale pages; the Export Report says why. Warnings, such as links without a page, don't stop it.

Below the output folder, **Project Settings > Assets Documentation** names the profiles that show the pages, or warns
when none does. With the default **Code Links** (Xref), links to types and members open their API pages in the site,
and DocFX reports any it can't find. In the editor, clicking a type or member link opens its API page in the active
profile's site once it's been generated: the published site when the profile has a Site URL, otherwise the local
preview. Without a page, the script opens as usual.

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
