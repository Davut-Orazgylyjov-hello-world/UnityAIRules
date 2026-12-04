# C# code style (details)

Read this file when a `check` message is unclear or you need an example. The short rules are in `AGENTS.md`.

## Naming

```csharp
namespace Game.Combat
{
    public interface IDamageable
    {
        void TakeDamage(int amount);
    }

    public class PlayerController : MonoBehaviour, IDamageable
    {
        public const int MaxLevel = 50;
        public static int GlobalCounter;
        public readonly int MaxHealth = 100;

        public int maxArmor;
        [SerializeField] private float {{SERIALIZED_EXAMPLE}};

        private readonly string _configPath = "/config/settings.json";
        private int _health;

        public int Health { get; private set; }

        public bool IsAlive()
        {
            return _health > 0;
        }

        public void TakeDamage(int amount)
        {
            _health -= amount;
        }
    }
}
```

| rule | meaning |
|---|---|
| N001 | class, struct, enum, record: PascalCase |
| N002 | interface: `I` + PascalCase adjective (`IDamageable`, `IMovable`) |
| N003 | method: PascalCase verb (`Attack`, `Extract`, `Explode`, `Walk`) |
| N004 | method parameter: camelCase |
| N005 | property: PascalCase |
| N006 | `bool` method reads as a question: `IsGameOver`, `HasStartedTurn`, `CanJump` |
| N010 | `const` and `static` fields, any access modifier: PascalCase |
| N011 | `public`/`protected readonly` field: PascalCase |
| N012 | `private` field, also `private readonly`: `_camelCase` |
| N013 | `public`/`protected` instance field: camelCase |
| N014 | `[SerializeField] private` field: {{SERIALIZED_STYLE}} (set by `serialized_private_field_style` in `AIRules/airules.config`) |
| N020 | namespace segments: PascalCase, no underscores or special characters |
| N021 | every type is declared inside a namespace |

Renaming rules:
- A field that Unity serializes (public, or `[SerializeField]`) keeps its data only with `[FormerlySerializedAs("oldName")]` (`using UnityEngine.Serialization;`).
- Methods referenced by name (UnityEvent in the Inspector, `Invoke`, `SendMessage`, Animation Events) break silently when renamed: update every binding or leave the name.
- `override` methods, interface implementations and Unity messages (`Awake`, `OnTriggerEnter`...) keep their given names.

### A name is a promise

A reader learns what a type or method does from its name alone and does not open it to check. So it does exactly what the name says and nothing else: no hidden side effects, no extra work unrelated to the name.

Wrong: reading gold also writes the save file.

```csharp
public int GetGold()
{
    _saveService.Save();
    return _wallet.Gold;
}
```

Right: each method does what it says, the caller decides when to save.

```csharp
public int GetGold()
{
    return _wallet.Gold;
}

public void SaveWallet()
{
    _saveService.Save();
}
```

- `Get`, `Find`, `Is`, `Has`, `Can` and properties never change state.
- When the work grows beyond the name, split the method or rename it so the name tells the whole truth.

## Formatting

F000. Source files are UTF-8. A file in another encoding is reported and never auto-fixed, so its text cannot be damaged.

F001. Never more than one blank line in a row, between members and inside methods.

F002/F003. One blank line before and after `if`, `for`, `foreach`, `while`, `do`, `switch`, `try`, `using (...)`, `lock`:

```csharp
int damage = CalculateDamage();
int armor = GetArmor();

if (damage > armor)
{
    ApplyDamage(damage - armor);
}

UpdateHud();
```

No blank line is needed when the statement is first in its block (right after `{`), last in its block (right before `}`) or follows a `case` label.

```csharp
private void Update()
{
    if (_isPaused)
        return;

    if (_target == null)
        return;

    foreach (Enemy enemy in _enemies)
    {
        enemy.Tick();
    }
}
```

F004. In one `if/else` chain every branch has braces or no branch has them:

```csharp
if (canWalk)
{
    Walk();
    PlayStepSound();
}
else
{
    Stop();
}
```

F005. No nested `if`s. Replace

```csharp
if (a)
{
    if (b)
    {
        if (c)
        {
            DoWork();
        }
    }
}
```

with guard clauses:

```csharp
if (a == false)
    return;

if (b == false)
    return;

if (c == false)
    return;

DoWork();
```

Inside loops use `continue` the same way. `max_if_nesting` in the config sets the allowed depth.

F006. The body of `if`, `else`, `for`, `foreach`, `while`, `do`, `using` and `lock` starts on its own line, with or without braces. `else` starts its own line too; `else if` stays together. `fix` moves a one-line body to the next line.

```csharp
if (isReady == false)
    return;

foreach (Enemy enemy in _enemies)
    enemy.Tick();
```

Wrong: `if (isReady == false) return;` and `if (isReady == false) { return; }`.

F007. Opening braces go on their own line for namespaces, types, methods and control statements. One-line blocks such as `{ get; set; }` are fine.

F008. No comments of any kind: `//`, `/* */`, `///` XML documentation and commented-out code. A comment repeats what the code must say itself and goes stale when the code changes. Move its meaning into names. Files with an `<auto-generated>` header are not checked.

Wrong:

```csharp
foreach (Enemy enemy in _enemies)
{
    // only living enemies the hero can see
    if (enemy.IsAlive && HasLineOfSight(enemy))
        enemy.TakeDamage(_damage);
}
```

Right:

```csharp
foreach (Enemy enemy in _enemies)
{
    if (IsVisibleTarget(enemy))
        enemy.TakeDamage(_damage);
}

private bool IsVisibleTarget(Enemy enemy)
{
    return enemy.IsAlive && HasLineOfSight(enemy);
}
```

F009. No loop inside a loop: `for`, `foreach`, `while`, `do` and `.ForEach(...)`, including a loop in a lambda that sits inside a loop. Every level of nesting multiplies what the reader has to keep in mind. A local function counts as a separate method.

Wrong:

```csharp
foreach (Squad squad in _squads)
{
    foreach (Warrior warrior in squad.Warriors)
    {
        warrior.Heal(amount);
    }
}
```

Right: the inner loop gets a name.

```csharp
foreach (Squad squad in _squads)
{
    HealWarriors(squad, amount);
}

private void HealWarriors(Squad squad, int amount)
{
    foreach (Warrior warrior in squad.Warriors)
    {
        warrior.Heal(amount);
    }
}
```

When the inner loop looks for a match, build an index once instead. That also turns N×M passes into N+M:

```csharp
Dictionary<int, Item> itemsById = _items.ToDictionary(item => item.Id);

foreach (Order order in _orders)
{
    if (itemsById.TryGetValue(order.ItemId, out Item item))
        order.Attach(item);
}
```

A 2D grid: a method per row, or one loop over a flat index:

```csharp
for (int index = 0; index < width * height; index++)
{
    Paint(index % width, index / width);
}
```

In `Update`, `FixedUpdate` and other per-frame code do not replace loops with LINQ chains: they allocate. Extract a method instead.

F010 (warning). A search with a predicate inside a loop (`Any`, `First`, `Where`, `Count`, `Find`... with a lambda) scans the whole collection on every pass. If it looks up matching items, build a `Dictionary`, `HashSet` or `ToLookup` before the loop.

F011. Negation is written as a comparison, never with `!`:

```csharp
if (isReady == false)
    return;

if (target == null)
    return;

if (collider is not BoxCollider box)
    return;
```

Wrong: `if (!isReady)`, `if (!target)`, `if (!(collider is BoxCollider box))`. For a Unity object use `== null`, for a type check `is not`.

F012. At most 3 checks in one condition. After two checks the third is easy to miss. Every part joined by `&&` or `||` is a check, parentheses included: `a && (b || c) && d` has 4. The limit holds for every condition: `if`, `while`, the ternary operator, `return`, a `bool` variable, a lambda. Arguments of a call and a lambda body are counted on their own; `is A or B` patterns are one check.

Wrong:

```csharp
if (Gain <= 0.01f || _focused == false || _devices.IsGamepad == false || Gamepad.current == null)
    return;
```

Right: name the groups, at most 3 checks in each.

```csharp
bool isSilent = Gain <= 0.01f || _focused == false;
bool hasNoGamepad = _devices.IsGamepad == false || Gamepad.current == null;

if (isSilent || hasNoGamepad)
    return;
```

A variable is evaluated at once. When a later check may run only after an earlier one passes (a null or index check, a costly call, a call with side effects), keep them in one group or make the later group a method, which `&&`/`||` still calls only when needed:

```csharp
return InUse && _client.IsInitialized && IsCloudEnabled();

private static bool IsCloudEnabled()
{
    return SteamRemoteStorage.IsCloudEnabledForAccount() && SteamRemoteStorage.IsCloudEnabledForApp();
}
```

## Unity usage

| rule | meaning |
|---|---|
| U001 | `GetComponent<T>()` on the same object needs `[RequireComponent(typeof(T))]` on the class |
| U002 | Number shown in the Inspector without `[Range]`/`[Min]`: a field of a `MonoBehaviour` or `ScriptableObject`, or of a `[Serializable]` type they show. Add limits when a wrong value can break the game. `[Serializable]` classes that only go to JSON are not checked |
| U003 | class derives from `MonoBehaviour` without using Unity callbacks, coroutines or serialized fields; marker components and components found with `GetComponent`, `TryGetComponent`, `AddComponent`, `RequireComponent` or an Inspector reference anywhere in the project are skipped |
| U004 | `DontDestroyOnLoad` outside Bootstrap: game-lifetime objects are created in Bootstrap |

```csharp
[RequireComponent(typeof(CharacterController))]
public class Character : MonoBehaviour
{
    [SerializeField, Range(0, 10)] private float {{SERIALIZED_EXAMPLE}};

    private CharacterController _controller;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
    }
}
```

`W` findings are heuristics. Fix them when they apply; never invent arbitrary `[Range]` limits just to silence U002.

## Zenject usage

| rule | meaning |
|---|---|
| Z001 | `[InjectOptional]` or `[Inject(Optional = true)]`: forbidden, a missing binding must fail at injection instead of leaving `null` |
| Z002 | a default value on a parameter of an `[Inject]` method (error) or on an interface parameter of a constructor in a Zenject project (warning): Zenject treats it as optional |

How to fix it: `architecture.md`, section Zenject.
