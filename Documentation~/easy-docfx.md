# With Easy DocFX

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
