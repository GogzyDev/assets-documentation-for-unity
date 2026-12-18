# Getting Started

A small documented level to try Assets Documentation on: two enemy prefabs, a spawn table, a scene with documented
objects, and a postprocessor of your own.

1. When you import the sample, it asks whether to copy its documentation into your project. Choose **Set Up**, or later
   **Window > Assets Documentation > Samples > Set Up Getting Started**. Documentation lives in the
   `AssetsDocumentation` folder next to `Assets`, which a sample can't import into, so the sample carries it in
   `Pages~` and copies only the pages your project doesn't have yet.
2. Select **Data/Forest Spawns** and look at the Documentation row at the top of the Inspector. Rest the pointer on it
   to read the page; click it to edit.
3. Open **Window > Assets Documentation > Project Documentation** to see every documented asset and object, including
   the two in the closed **Forest** scene.
4. Change a weight in **Forest Spawns**: its **Spawns** section goes out of date until you refresh it.
5. Optionally, export the pages in **Project Settings > Assets Documentation**. With Easy DocFX, add a Folder section
   with the export folder to a profile, and every site build exports them first.

What's inside:

| Folder | Content |
| --- | --- |
| `Prefabs/`, `Data/`, `Scenes/` | The documented assets. |
| `Runtime/` | `Spawner` and `SpawnTable`, which the pages link to. |
| `Editor/SpawnTablePostprocessor.cs` | A postprocessor that lists a spawn table's enemies, with links and chances. |
| `Editor/GettingStartedSetup.cs` | Copies `Pages~` into the project's `AssetsDocumentation` folder. |
| `Pages~/` | The sample's documentation, one folder per asset, named by the asset's GUID. |

To remove the sample, delete its folder, then use **Remove Orphans** in the Project Documentation window to remove its
documentation.
