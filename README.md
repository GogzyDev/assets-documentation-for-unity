# Assets Documentation

Write Markdown documentation for your Unity project's assets, folders, scenes and prefabs, and the objects inside
them, and read it in the editor where the asset is.

- **In the Inspector:** rest the pointer on a documented object's Documentation row to read its page without leaving
  the Inspector.
- **Edit window:** Markdown with a live preview, and links to assets, scene objects, types, members and files that
  survive renames and moves.
- **Generated sections:** written from the object itself and kept in step with it, such as a prefab's components or a
  ScriptableObject's fields. Write your own in C#.
- **Project Documentation:** every documented asset and object in one tree, with its page beside it.
- **Export:** optionally write the documentation as Markdown pages for a documentation site.
- **Scripting and automation:** an API and events for your own editor tools, batchmode export and checks for CI, and
  Unity CLI commands.
- **Easy DocFX integration:** with [Easy DocFX](https://github.com/GogzyDev/easy-docfx-for-unity) installed, the
  asset pages become a section of your project's documentation site, exported before every build, and links to your
  scripts lead to their API pages.

## Install

From [OpenUPM](https://openupm.com/packages/com.gogzydev.assets-documentation/):

```
openupm add com.gogzydev.assets-documentation
```

Or in **Package Manager > + > Install package from git URL**:

```
https://github.com/GogzyDev/assets-documentation-for-unity.git#upm
```

Add `#<version>` instead of `#upm` to pin a release, such as `#1.0.0`.

## Get started

Select an asset and tick **Documentation** under the Inspector's header. To try it first, import the **Getting
Started** sample from the Package Manager and follow its README. The
[documentation](https://gogzydev.github.io/assets-documentation-for-unity/) covers editing, links, generated sections,
export, scripting, CI and troubleshooting.

## Requirements

Unity 6.6 or newer. Easy DocFX is optional.

## License

MIT. See [LICENSE](LICENSE.md). The package includes Markdig; see
[Third Party Notices](Third%20Party%20Notices.md).
