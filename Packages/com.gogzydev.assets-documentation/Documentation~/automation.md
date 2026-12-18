# Automation

Assets Documentation runs without anyone at the editor: in batchmode for CI, and through the Unity CLI for scripts and
agents working with an open editor. For your own editor tools, see [Scripting](scripting.md).

## Batchmode

Two entry points run with Unity in batchmode (the project must not be open in an editor):

```
Unity -batchmode -nographics -projectPath <project> -executeMethod AssetsDocumentation.DocumentationCommandLine.Export -logFile -
Unity -batchmode -nographics -projectPath <project> -executeMethod AssetsDocumentation.DocumentationCommandLine.Check -logFile -
```

- **Export** writes the pages with the project's export settings. `-outputFolder <folder>` writes somewhere other than
  the settings' folder.
- **Check** checks the documentation without writing anything, for a pull request check. Broken links, including
  links to types and members that no longer exist, are errors. Documentation whose object no longer exists and
  out-of-date generated sections are warnings.

Both take `-warningsAsErrors`, which fails on warnings too. Unity exits with `0` when all is well, `1` when the command
fails or finds errors (the log lists them), and `2` when the command line is wrong.

In GitHub Actions, [GameCI](https://game.ci)'s builder runs either method as its build method, for example as a check
on every pull request (see GameCI's documentation for the Unity license secrets):

```yaml
- uses: game-ci/unity-builder@v6
  env:
    UNITY_EMAIL: ${{ secrets.UNITY_EMAIL }}
    UNITY_PASSWORD: ${{ secrets.UNITY_PASSWORD }}
  with:
    targetPlatform: StandaloneLinux64
    buildMethod: AssetsDocumentation.DocumentationCommandLine.Check
    customParameters: -warningsAsErrors
    versioning: None
```

## Unity CLI

With the [Unity CLI](https://docs.unity.com/en-us/unity-cli/use-unity-cli) and the `com.unity.pipeline` package
installed, an open editor runs `unity command assets-docs <command>`:

| Command | What it does |
|---|---|
| `list [--path <asset or folder>]` | Lists the documented objects. |
| `show --target <target> [--generated]` | Shows an object's text and postprocessors; with `--generated`, the whole page. |
| `write --target <target> (--text <markdown> \| --file <file>)` | Replaces an object's text, documenting it if needed. |
| `remove --target <target>` | Removes an object's documentation. |
| `refresh [--target <target>] [--force]` | Refreshes out-of-date generated sections. |
| `check [--path <asset or folder>] [--warnings-as-errors]` | Checks without exporting, like `DocumentationCommandLine.Check`. |
| `export [--output-path <folder>] [--warnings-as-errors]` | Exports the pages. |
| `status` | Shows the last export's result. |
| `orphans [--remove]` | Lists documentation whose object no longer exists, or removes it. |

A target is an asset path (`Assets/Prefabs/Crate.prefab`), an asset path with the object's hierarchy path after `#`,
or the `asset:` link that `list` prints. The hierarchy path starts below a prefab's root
(`Assets/Prefabs/Crate.prefab#Lid`) and at a root GameObject in a scene (`Assets/Scenes/Level.unity#Door/Hinge`). A
closed scene isn't opened; it's read in the background.
