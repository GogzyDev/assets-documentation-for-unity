# Scripting

Editor code can do everything the windows do: document objects, write their text, add postprocessors, react to
changes and export. The API is in the `AssetsDocumentation` namespace of the `AssetsDocumentation.Editor` assembly;
reference it from an editor assembly. The [API reference](xref:AssetsDocumentation) lists every member.

## Naming documented objects

A `DocumentId` names a documented object: an asset or folder by its GUID, or an object inside a scene or prefab by its
file ID as well. It also reaches objects in scenes that aren't open, so most methods take either the object or its id.

```csharp
DocumentId id = Documentation.Document(prefab);   // documents it, or returns the id it already has
string link = id.ToString();                       // "asset:<guid>", the link form pages use
DocumentId.TryParse(link, out DocumentId again);   // reads it back
DocumentId folder = DocumentId.ForAsset(AssetDatabase.AssetPathToGUID("Assets/Prefabs"));
```

`DocumentId.TryGet(target, out id, out problem)` gives an object's id without documenting it, or says why it has none,
such as a GameObject in a scene that was never saved.

## Reading and writing

| Method | What it does |
| --- | --- |
| `IsDocumented`, `Document`, `Remove` | Whether an object is documented; document it; remove its documentation. |
| `GetMarkdown(id, includeGenerated)` | Its text as written, or with `includeGenerated` the whole page with its generated sections. |
| `SetMarkdown` | Replaces its text, documenting it first if needed. Writes only when the text changed. |
| `GetDocumented(path)` | Every documented object, or those of one asset or of a folder and its subfolders, ordered by asset path. |
| `Find`, `GetName`, `GetAssetPath` | The loaded object (null when its scene is closed), its name, and its asset's path. |
| `Link(target, text)` | A Markdown link to an object, a type or a member, as **Insert Link** writes it. Unity's own types and members link to the Scripting Reference. |

```csharp
var crate = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Crate.prefab");
Documentation.SetMarkdown(crate, $"A breakable crate. Spawned by {Documentation.Link(typeof(CrateSpawner))}.");
Debug.Log(Documentation.GetMarkdown(crate, includeGenerated: true));
```

## Postprocessors

`GetPostprocessors` returns copies of an object's postprocessors, so changing one changes nothing until you save the
list with `SetPostprocessors`. `AddPostprocessor` adds one to a documented object, after checking that it applies to
the object and running its `OnAdded`, as **Add…** does.

The built-in postprocessors, such as `ComponentsPostprocessor` or `HierarchyPostprocessor`, can be added from code
with their default settings, and so can your own (see
[Writing a postprocessor](generated-sections.md#writing-a-postprocessor)).
To add built-ins with other settings, configure them once on an object in the edit window and copy them:
`Documentation.SetPostprocessors(id, Documentation.GetPostprocessors(templateId))`.

`HasOutOfDateSections` tells whether an object's generated sections need refreshing, and `RefreshGeneratedSections`
refreshes them, for one object's asset or for every documented asset. Refreshing an object in a closed scene loads
the scene in the background.

## Exporting

`DocumentationExporter.Export()` exports with the project's settings, or into another folder with
`Export(outputFolder)`, and returns an `ExportResult`: whether it succeeded, the files written, left unchanged and
deleted, and each problem with its level, page and documented object. `DocumentationExporter.LastResult` is the last
export's result, from this session or an earlier one.

## Events

`DocumentationEvents` tells you when documentation changes, whatever changed it: the Inspector, the windows, your code,
the command line, or Unity (deleting an asset deletes its documentation, and moving a GameObject to another scene moves
its documentation).

| Event | Raised when |
| --- | --- |
| `Documented` | An object gets documentation. `Target` is the object, or null when its scene is closed. |
| `Undocumented` | An object's documentation is removed, or its asset deleted. |
| `Saved` | An object's text is saved with new content. |
| `PostprocessorsChanged` | An object's postprocessors are added, removed, reordered or changed. |
| `SectionsGenerated` | An object's generated sections were generated again. |
| `ExportStarting` | An export starts. `Fail(message)` stops it before anything is written. |
| `ExportFinished` | An export ends, with its `ExportResult`. |

Moving a GameObject to another scene raises `Documented` for its new id and `Undocumented` for its old one, both with
`Moved` set; code that sets up new documentation usually skips those.

Events are raised on the main thread after the change is stored, so a handler may call `Documentation`, which raises its
own events from inside the handler. An exception in a handler is logged and doesn't stop the change or the other
handlers. Subscribe from an `[OnCodeLoaded]` method and unsubscribe in `[OnCodeUnloading]`, on a `partial` class, so
handlers are in place before anything is documented and go away when scripts reload.

For example, to give every prefab documented from now on a Components section:

```csharp
using AssetsDocumentation;
using UnityEditor;
using UnityEngine;

static partial class DefaultSections
{
    [OnCodeLoaded]
    static void Subscribe() => DocumentationEvents.Documented += OnDocumented;

    [OnCodeUnloading]
    static void Unsubscribe() => DocumentationEvents.Documented -= OnDocumented;

    static void OnDocumented(DocumentedEventArgs args)
    {
        // A prefab asset documented for the first time; not a GameObject that moved between scenes.
        if (!args.Moved && args.Id.IsAsset && args.Target is GameObject)
        {
            Documentation.AddPostprocessor(args.Id, new ComponentsPostprocessor());
        }
    }
}
```

If the object's edit window is open with unsaved changes, it keeps them and adds what the handler added, so saving the
window keeps both.
