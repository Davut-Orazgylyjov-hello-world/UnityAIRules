# Project structure (details)

Read this file before creating folders or moving assets. Verify with `structure`.

## Assets root
Own project content lives in root folders that start with `_`, so they sort first and are easy to tell from imported content:

| folder | content |
|---|---|
| `_Audio` | music, SFX, mixers |
| `_Fonts` | fonts and font assets |
| `_Input` | input action assets |
| `_Materials` | materials, shaders |
| `_Meshes` | models |
| `_Prefabs` | prefabs and prefab variants |
| `_Scenes` | scenes |
| `_Scripts` | all project C# code |
| `_Sprites` | sprites, UI images |
| `_Textures` | textures |
| `_Packs` | third-party asset packs, one subfolder per pack |

- Plugins and SDKs go to `Assets/Plugins/`.
- A third-party pack of a single kind may go straight into the matching folder: materials into `_Materials`, sounds into `_Audio`.
- No other folders and no loose files in `Assets/`. Allowed exceptions are Unity special folders listed in `allowed_root_folders` (`Editor`, `Resources`, `StreamingAssets`, `Gizmos`, `Settings`...).
- `init-structure` creates the missing standard folders.

## Checker codes
| rule | meaning |
|---|---|
| S001 | root folder in `Assets/` that is neither `_Folder` nor an allowed special folder |
| S002 | loose file directly in `Assets/` |
| S003 | C# script inside a `_Folder` other than `_Scripts` (Editor scripts excepted) |

## Scripts
- All runtime code is under `Assets/_Scripts`, grouped by feature: `_Scripts/Gameplay`, `_Scripts/UI`, `_Scripts/AI`.
- The namespace mirrors the folder: `Assets/_Scripts/UI/Windows/ShopWindow.cs` is `<Root>.UI.Windows.ShopWindow`. `new` does this for you.
- Code under `Assets/_Packs/`, `Assets/Plugins/` and other paths in `code_exclude` is third-party: do not restyle it and do not check it.
