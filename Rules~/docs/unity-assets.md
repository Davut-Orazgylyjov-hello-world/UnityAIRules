# Scenes, prefabs and assets (details)

Read this file before editing scenes, prefabs, materials or model import settings. Verify with `scene check` and `assets check`; both need the Unity Editor.

## Prefabs (P001)
- Every object placed in a scene is an instance of a prefab or of a prefab variant. Changing one prefab then updates every marker, house or rock; nobody hunts for copies in scenes.
- Prefab variant: a prefab that inherits from another one and stores only its differences (a red house, a house without one prop or script). Create a variant when an object is "the same thing, slightly different"; editing the base prefab updates all variants.
- Not required to be prefabs (list in `scene_prefab_exempt`): empty group objects of the hierarchy, lights, cameras, reflection probes, light probe groups, volumes, the EventSystem.
- New scene content: create or reuse a prefab in `Assets/_Prefabs`, then instantiate it. Do not build one-off objects directly in the scene.

## Static flags (P002, P003)
- An object that never moves, is never animated and is never enabled or disabled at runtime is Static with every flag on (the `Everything` entry of the Static dropdown).
- A partly static object (some flags only) is an error. `scene fix` sets all flags on partly static objects and on everything under a `Static` group.
- A Static object with an Animator, Animation or Rigidbody is reported: either it is not static or the component is not needed.

## Scene hierarchy (P004, P005)

```
Environment
  <Location>            one per area: Tavern, City, ...
    Lights
      Realtime
      Baked
      Mixed
    Models              dynamic models
    Props               dynamic props
    Static
      Models            static models, all Static flags on
      Props             static props, all Static flags on
```

- `scene scaffold <Location>` creates this tree in the active scene.
- A light sits in the `Lights` group that matches its Mode (Realtime, Baked, Mixed).
- Existing scenes may use the spelling `Backed` for the baked group; the checker accepts both, new groups use `Baked`.

## Materials (A001)
Enable GPU Instancing is on for every material in `Assets/` (Inspector: Advanced Options). `assets fix` turns it on everywhere.

## Models (A002)
Read/Write is on in the Model tab of every model's import settings. `assets fix` enables it and reimports.
