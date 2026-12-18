# Editing documentation

Select an asset, a folder, or a GameObject in a scene or a prefab. Under the Inspector's header, tick
**Documentation** to document it: the edit window opens with the Markdown on the left and the rendered page on the
right, which updates as you type. Save with **Save** or Ctrl+S (Cmd+S on macOS); closing the window with unsaved
changes asks first.

A documented object's header row is tinted. Rest the pointer on it to read the documentation in a popup, or click
**Edit** to change it. Untick **Documentation** to remove it.

In the edit window, drag assets, scene objects and scripts into the text to [link](links.md) to them, and add
[generated sections](generated-sections.md) in the **Generated Sections** panel.

Components aren't documented on their own: document their GameObject instead. Objects in a scene that has never been
saved can't be documented yet; the row says so until you save the scene.

## The Project Documentation window

**Window > Assets Documentation > Project Documentation** lists everything documented, in a tree that mirrors the
Project window. Select an entry to read its page beside the tree; double-click it to edit it, or right-click to select its
object or remove its documentation. The buttons left of the search expand or collapse the whole tree, and the window
remembers what you fold.
**Remove Orphans** finds documentation whose object no longer exists and removes it after you confirm.

## Writing Markdown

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

## Preferences

**Edit > Preferences > Assets Documentation** (Unity > Settings on macOS) sets, for you only:

- the tint of a documented object's header row,
- whether the popup opens when the pointer rests on the header (**Hover**) or with a **Docs** button,
- whether it opens under the header or beside the Inspector,
- how long the pointer rests before it opens, and how long it stays after the pointer leaves.
