# Getting started

## Requirements

Unity 6.6 or newer. Assets Documentation is editor-only: it adds nothing to builds of your game, needs no account or
service, and makes no network requests.

## Install

From [OpenUPM](https://openupm.com/packages/com.gogzydev.assets-documentation/), with
`openupm add com.gogzydev.assets-documentation`, or in **Package Manager > + > Install package from git URL** with
`https://github.com/GogzyDev/assets-documentation-for-unity.git#upm` (`#upm` is the latest release; a version such as
`#1.0.0` pins one).

## Try the sample

Import the **Getting Started** sample from the package's **Samples** tab in the Package Manager. It asks whether to copy
its documentation into your project; if you say no, choose **Window > Assets Documentation > Samples > Set Up Getting
Started** later. Its README walks you through a small documented level: prefabs, a scene, a spawn table and a
postprocessor of its own.

## Document your first asset

1. Select a prefab in the Project window.
2. Under the Inspector's header, tick **Documentation**. The edit window opens, with Markdown on the left and the page
   on the right.
3. Write a line about the prefab, then drag another asset from the Project window into the text to link to it.
4. In **Generated Sections**, click **Add…** and pick **Components**: the page now lists the prefab's components.
5. Press **Save** (Ctrl+S, Cmd+S on macOS).

The Inspector's header row is now tinted; rest the pointer on it to read the page without leaving the Inspector. The
documentation is saved in the `AssetsDocumentation` folder next to `Assets`: commit it with the project.

Next, read [Editing documentation](editing.md), or [Exporting pages](export.md) to publish the pages on a site.
