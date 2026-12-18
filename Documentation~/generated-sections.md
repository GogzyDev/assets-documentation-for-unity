# Generated sections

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

## Built-in postprocessors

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

## Writing a postprocessor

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
