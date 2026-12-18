---
name: Forest Spawns
---
The enemies the Forest's [Spawner](asset:d2ceb860ba2c5758eaa41b7789b200b3/1641056046) picks from. Each entry's weight is how likely it is
to be picked, relative to the others: the [`Spawner.Pick`](member:AssetsDocumentation.Samples.GettingStarted.Spawner.Pick) method rolls against their sum.

The **Spawns** section below is written by `SpawnTablePostprocessor`, the sample's own postprocessor (in the sample's
`Editor` folder). Change a weight in the Inspector and the section goes out of date; **Refresh** brings it up to date.
