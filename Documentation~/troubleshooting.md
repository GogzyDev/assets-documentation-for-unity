# Troubleshooting

**A GameObject can't be documented: the row says to save the scene.**
Objects get a stable ID only once their scene is saved. Save the scene, then tick **Documentation**.

**A component can't be documented.**
Components aren't documented on their own; document their GameObject and add the **Components** or **Serialized
Fields** postprocessor to describe them.

**A link shows in red.**
Its target was deleted, or a type or member was renamed. The edit window lists broken links under the text; link the
target again. `DocumentationCommandLine.Check` and `unity command assets-docs check` find every broken link in the
project.

**A generated section says it's out of date.**
Something it reads changed. Click **Refresh** in the bar or in the Inspector's Documentation row. If a section never
goes out of date when it should, its postprocessor doesn't declare what it reads; see
[Writing a postprocessor](generated-sections.md#writing-a-postprocessor).

**A postprocessor shows as missing.**
Its class was renamed, moved or deleted. Its settings stay saved: restore the class, or rename it with `[MovedFrom]`
so it's found again, or remove it from the list.

**Documentation is still listed after its GameObject was deleted.**
Documentation stays until you remove it, so a prefab that fails to load or a change you undo never loses it. Use
**Remove Orphans** in the Project Documentation window.

**An image doesn't show.**
Images load from the project only, by a path such as `Assets/Docs/diagram.png`. A web address shows the image's alt
text, since the editor never downloads anything.

**The export lists links without a page.**
Their target isn't documented, is excluded by the export's folders, or was deleted, so it has no page. The link is
written as its text. Double-click the problem in the Export Report to edit the page it's on.

**Easy DocFX builds the site without the asset pages.**
The profile needs a **Folder** section with the export's output folder. **Project Settings > Assets Documentation**
names the profiles that show the pages, or warns when none does.

**The console shows an error from a `DocumentationEvents` handler.**
An exception in a handler is logged with the handler's name; the change itself was saved. Fix the handler.
