---
name: Hollow_Village
---
# Hollow Village

The only level. The player starts south of the [well](asset:2493b1c97832abae5b597b8820f68501/186432649), the camp is
to the west and the chapel closes the north side.

<img src="Assets/TestFixtures/Showcase/Art/Textures/Cobblestone_Albedo.png" width="96"> <img src="Assets/TestFixtures/Showcase/Art/Textures/Wood_Planks.png" width="96"> <img src="Assets/TestFixtures/Showcase/Art/Textures/Ghoul_Skin.png" width="96">

## Layout

- **Environment**: static geometry, lightmapped.
- **Gameplay**: everything with a script. Prefab instances only, no unpacked prefabs.
- **Audio**: ambience. Positional sounds live on their objects.
- **Debug**: editor-only helpers, inactive in builds.

## Checklist before committing the scene

- [ ] Lighting rebaked
- [ ] No unapplied overrides on the [player](asset:2493b1c97832abae5b597b8820f68501/8740835139141299494)
- [ ] Spawn points reachable on the NavMesh
