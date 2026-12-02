# Tools reference

One command set, four ways to call it:

| where | how |
|---|---|
| Unity open, MCP for Unity connected | tool `ai_rules` with parameter `Command`, e.g. `Command = "check"` |
| shell, no Unity needed (.NET SDK 8+) | `dotnet run --project AIRules/cli -- check` |
| Unity closed, CI | `Unity -batchmode -projectPath . -executeMethod DayZeroStudio.UnityAIRules.Editor.AIRulesBatch.Run -airules "check --all" -logFile -` |
| people | menu `Tools/AI Rules/...` |

The shell CLI runs only the commands that need no Unity: `rules`, `check`, `fix`, `new`, `map`, `structure`, `init-structure`.

## Commands

`rules [topic]`
Prints the mandatory rules from `AGENTS.md`; with a topic (`code-style`, `architecture`, `unity-assets`, `project-structure`, `tools`) prints that detail file. Meant for clients that do not load `AGENTS.md` themselves, such as a chat connected only through MCP.

`check [paths...] [--all] [--base <git-ref>] [--no-warn] [--max N]`
C# style report. Without paths it checks files changed in git (staged, unstaged, untracked). `--all` checks every script in `Assets/` except `code_exclude`. `--base origin/main` adds files changed since that ref (for CI). `--no-warn` hides `W` lines. `--max 0` removes the line cap. Exit code 1 when there are `E` lines.

`fix [paths...] [--all]`
Applies safe fixes (F001, F002, F003: blank lines; F006: moves a one-line statement body to its own line), then prints the remaining report. It never renames anything, keeps each file's line endings and BOM, and skips files that are not UTF-8 (F000).

`new <mono|class|static|so|interface|enum> <path>`
Creates a script with the right namespace and layout. A path without `Assets/` is relative to `scripts_root`: `new mono Gameplay/PlayerHealth` creates `Assets/_Scripts/Gameplay/PlayerHealth.cs`.

`map [folder] [--members]`
Project overview in one call: Unity version, packages, folder sizes, scenes, asmdefs and every type with its base types. `map Assets/_Scripts/UI --members` adds public members for one folder. Use it instead of listing and opening files.

`structure`, `init-structure`
Check the `Assets/` root; create the standard folders.

`scene check`, `scene fix`, `scene scaffold <Location>` (Unity only)
Check open scenes (P001 prefabs, P002/P003 Static flags, P004/P005 hierarchy and lights); fix Static flags; create the `Environment/<Location>` group tree. Scenes are changed but not saved.

`assets check [folder]`, `assets fix [folder]` (Unity only)
Materials without GPU Instancing (A001) and models without Read/Write (A002); `fix` corrects all of them.

`sync` (Unity only)
Rewrites the generated files in the project root from the installed package version. Runs automatically when the package or `airules.config` changes.

## Report format

```
Assets/_Scripts/Gameplay/PlayerHealth.cs
  12 E N012 private field 'health' must be _camelCase -> '_health'
  30 E F002 blank line required before 'if'
  41 W U001 GetComponent<Rigidbody>() on the same object: add [RequireComponent(typeof(Rigidbody))] to 'PlayerHealth'
2 errors, 1 warnings in 1 of 3 files. Run 'fix' to auto-fix 1.
```

`line severity rule message`. `E` must be fixed. `W` is a heuristic: fix it when it applies. Rule groups: `N` naming, `F` formatting, `U` Unity usage, `Z` Zenject (see `code-style.md`), `S` structure (`project-structure.md`), `P` scenes and `A` assets (`unity-assets.md`).

## Configuration: `AIRules/airules.config`
`key = value` lines; the package never overwrites this file.

| key | default | meaning |
|---|---|---|
| `root_namespace` | project folder name | root namespace for `new` |
| `serialized_private_field_style` | `camelCase` | `camelCase`, `_camelCase` or `any` for `[SerializeField] private` fields |
| `max_if_nesting` | `1` | allowed `if` depth; `1` reports every `if` nested in another `if` (F005) |
| `require_namespace` | `true` | report types outside a namespace (N021) |
| `scripts_root` | `Assets/_Scripts` | home of project code |
| `root_folders` | `_Audio, ...` | folders created by `init-structure` |
| `allowed_root_folders` | `Editor, Plugins, ...` | non-underscore folders allowed in `Assets/` |
| `code_exclude` | `Assets/_Packs/, Assets/Plugins/, ...` | path fragments skipped by `check`, `fix`, `map` |
| `scene_root`, `scene_location_groups` | `Environment`, `Lights/Realtime, ...` | required scene hierarchy |
| `scene_prefab_exempt` | `Camera, Light, ...` | component types that need not be prefabs |
| `agent_pointer_files` | `CLAUDE.md, GEMINI.md, QWEN.md` | files that import `AGENTS.md` |
| `auto_sync` | `true` | sync generated files when the package changes |
| `max_report_lines` | `60` | report line cap |
