# When a handler redraws

The question for steps 1.5 and 3.1: after an `[OnEvent]` handler runs, when does the component redraw?

## What the binding does today

The reference redraws after every handler that ran to the end, unless the attribute says `Render = false`:

```csharp
if (pipeline is null)
    await handler(@event, CancellationToken.None);
else
    completed = await pipeline.Run(token => handler(@event, token));

// A run that was replaced by a newer one shows nothing.
if (completed && render)
    requestRender();
```

"Ran to the end" includes returning early. A handler that looks at the event, decides it is not for this component
and returns, still redraws the component.

## What Pace has

`Pace.Client` has 94 `[OnEvent]` handlers. Twelve say `Render = false`, one uses `[Condition]`, and about twenty
start with a guard and a `return`. Each of those twenty redraws its component for events it ignored.

The clearest case is the popup menu in `Pace.Components/Menus/PopupMenu.razor`. Every menu closes itself when
another one opens:

```csharp
[OnEvent]
private async Task OnOpened(Opened opened)
{
    if (opened.MenuId == _id)
        return;

    await Close(false);
}
```

A lesson list has one menu per row (`LessonRow.razor:64`). Open one menu in a list of thirty rows and thirty
handlers run, twenty-nine return at the guard, and thirty rows redraw. The same shape is in `AppShell.razor:325`,
which guards on `_searchText` before asking for a render it would get anyway.

## Option A: keep it, and guard with `[Condition]`

The reference already has a way to stop the handler before it runs:

```csharp
[OnEvent]
[Condition(nameof(IsAnotherMenu))]
private Task OnOpened(Opened opened) => Close(false);

private bool IsAnotherMenu(Opened opened) => opened.MenuId != _id;
```

The condition runs first, and when it is false the handler does not run and nothing redraws. This works today, and
Pace uses it once. The cost is a second method per handler, named by a string, for what is one line of logic.

## Option B: the handler says whether it changed anything

A handler may return `bool`, `Task<bool>` or `ValueTask<bool>`. True means something changed and the component
redraws. False means nothing did and it does not. A handler that returns nothing behaves as today.

```csharp
[OnEvent]
private async Task<bool> OnOpened(Opened opened)
{
    if (opened.MenuId == _id)
        return false;

    await Close(false);
    return true;
}
```

Thirty handlers still run, since the bus cannot know which menu the event is for, but only the one that closed
redraws. The guard and the decision are in the same place, and nothing is hidden: the return value is the whole rule.

`Render = false` keeps its meaning and wins over the return value. `[Condition]` stays for a rule that is shared by
several handlers or that needs to run before a debounce.

### How the runtime would do it

The binder takes one shape, `Func<TEvent, CancellationToken, Task<bool>>`. The generator wraps a `void` or `Task`
handler so that it returns true, and passes a `bool` handler through. The binding then redraws when the run
completed, the handler returned true and `Render` is on. Three lines change in `EventBinding`.

### What has to change elsewhere

- The generator accepts the three bool returns on an `[OnEvent]` method. A method that is both `[OnEvent]` and
  `[EventEmitter]` cannot return `bool`, since the emitter would publish the bool as an event; that is a diagnostic.
- `IAstraBinder.On` changes its handler parameter type. It is used by generated code only, so nothing in Pace
  breaks.

## What this does not fix

A handler that changes a field and returns true still redraws the whole component, and a layout that cascades a new
value redraws every page under it. Those are Pace-side shapes, listed in the audit. Blazor already merges several
`StateHasChanged` calls that arrive before the next render into one render, so a render queue in the scope would
gain little and is not proposed.

## Recommendation

Option B, with `[Condition]` kept. The twenty guarded handlers in Pace become one line longer and stop redrawing for
nothing, and the rule is visible in the signature.
