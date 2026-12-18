# Links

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
