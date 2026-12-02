# Architecture rules (details)

Read this file before adding a new system, service, manager or MonoBehaviour.

## Namespaces
- Every class, interface and enum is inside a namespace, so project types never clash with Unity, Asset Store or test code.
- PascalCase, no underscores or special characters. Sub-namespaces follow features: `Game.GameFlow`, `Game.AI`, `Game.UI`.
- Put `using` directives at the top of the file instead of repeating the namespace prefix.
- The root namespace is `root_namespace` in `AIRules/airules.config`; `new` derives the rest from the folder under `Assets/_Scripts`.

## Bootstrap
- Services, controllers and singletons that live for the whole game and are used by many scripts are created and initialized in Bootstrap, nowhere else. Self-creating singletons and `DontDestroyOnLoad` calls scattered across scripts cause hidden order bugs.
- Initialization order matters. Do not reorder existing Bootstrap steps unless the task requires it; add new steps after their dependencies.

## Patterns
Add a pattern only when it removes a real problem. A factory for a single product type, an event bus for one listener or an interface with one implementation and no test double only add weight.

## Zenject
Applies to projects that use Zenject/Extenject.
- `[InjectOptional]` and `[Inject(Optional = true)]` are forbidden (Z001). An optional dependency that is not bound stays `null` without any error: the system or module silently does nothing and nobody finds out.
- Every dependency is required: `[Inject] private IAnalytics _analytics;` or a plain constructor parameter. A missing binding then fails at injection and names the type.
- Removing the attribute from existing code: check that the type is bound in every context (project, scene, sub-container) where the class is created, and add the missing binding to the installer.
- Do not swap it for another silent fallback such as `TryResolve` or `HasBinding` checks.

## When to derive from MonoBehaviour
Derive only when one of these is true:
1. The entity must exist in a scene and interact with the world through a GameObject and components.
2. It needs what MonoBehaviour provides: `Awake`, `Start`, `Update`, coroutines, Inspector serialization.

Otherwise write a plain C# class. Costs of MonoBehaviour:
- No constructor: Unity owns creation and lifetime.
- Always tied to a GameObject; created through `Instantiate`/`AddComponent`, not `new`.
- Tightly coupled to Unity, harder to test as plain C# code.
- You cannot freely control when it is created or when its methods run.

## Logic and visuals
Logic owns state and behaviour; visuals only display that state. A health component does not drive animation, VFX or UI: it changes state and notifies listeners.

```csharp
public class Health
{
    public event Action<int> Changed;
    public event Action Died;

    private int _current;

    public void TakeDamage(int amount)
    {
        if (amount <= 0)
            return;

        _current = Math.Max(0, _current - amount);
        Changed?.Invoke(_current);

        if (_current == 0)
            Died?.Invoke();
    }
}
```

Views (`HealthBarView`, `DeathEffects`) subscribe to these events. Use C# events, UnityEvent or interfaces as the connection points. Result: logic is testable and reusable, visuals can be replaced without touching mechanics.

## Defensive checks
Check anything that can fail before using it:

```csharp
if (player == null)
    throw new ArgumentNullException(nameof(player));
```

In MonoBehaviour callbacks, where an exception would break the frame, `Debug.LogError` plus early return is acceptable.

## RequireComponent
If a component must sit on the same object and you fetch it with `GetComponent`, declare it:

```csharp
[RequireComponent(typeof(CharacterController))]
public class Character : MonoBehaviour
{
    private CharacterController _controller;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
    }
}
```

## Range
Numbers that designers edit in the Inspector or in ScriptableObjects and that can break the game get `[Range(min, max)]` (or `[Min]`):

```csharp
[SerializeField, Range(0, 10)] private float {{SERIALIZED_EXAMPLE}};
```
