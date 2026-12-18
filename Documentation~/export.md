# Exporting pages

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

To export from CI, see [Automation](automation.md); to publish the pages with DocFX, see
[With Easy DocFX](easy-docfx.md).
