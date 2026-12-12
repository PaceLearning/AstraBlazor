# Changing one part of the page without a full render

The question behind `redraw.md` and `queries.md`: when a `[Mutable]` property or a query result changes, can Astra
change the one text node or attribute that showed it, instead of asking Blazor to render and diff the whole
component?

What follows is read from the Blazor source at `dotnet/aspnetcore`, branch `release/10.0`, the version the
packages in `Directory.Packages.props` come from. File names are given so each claim can be checked.

## How Blazor draws

1. **A render is requested, never declared.** `StateHasChanged` in `ComponentBase.cs` calls
   `RenderHandle.Render(fragment)`, which calls `Renderer.AddToRenderQueue`. The component hands over a function
   that builds its whole tree. There is no API that says "this text changed"; there is only "draw me again".
2. **The request runs at once.** `AddToRenderQueue` in `Renderer.cs` enqueues the component and, if no batch is in
   progress, calls `ProcessRenderQueue` immediately. Nothing is deferred to a tick. Two `StateHasChanged` calls in
   one synchronous stretch make one render only because `ComponentBase` keeps a `_hasPendingQueuedRender` flag,
   and the second call returns at that flag. After an `await`, the flag is clear and the next call renders again.
3. **The diff is per component and never looks at the DOM.** `ComponentState.RenderIntoBatch` runs the fragment
   into a fresh `RenderTreeBuilder`, swaps it with the previous one, and `RenderTreeDiffBuilder.ComputeDiff`
   compares the two frame arrays. A text frame is compared by `string.Equals` and becomes an `UpdateText` edit
   with a sibling index. The DOM is not consulted at any point.
4. **Child components render when the parent does, unless every parameter is a known immutable type.**
   `ChangeDetection.MayHaveChanged` knows the primitives, `string`, `DateTime`, `Guid`, `DateOnly`, `TimeOnly`,
   enums and `EventCallback`. Any other type, a DTO, a list, a query result, means `SetParametersAsync` is
   called, and `ComponentBase` then renders unless `ShouldRender` returns false.
5. **The batch goes to JavaScript whole.** WebAssembly: `WebAssemblyRenderer.UpdateDisplayAsync` passes a
   pointer to the batch through `[JSImport("Blazor._internal.renderBatch")]`, and JavaScript reads the frames out
   of the heap synchronously. Server: `RemoteRenderer.UpdateDisplayAsync` serializes it with `RenderBatchWriter`
   and sends it as the SignalR message `JS.RenderBatch`, with at most a few batches unacknowledged at a time.
6. **JavaScript keeps its own mirror of the tree.** `BrowserRenderer.applyEdits` finds the target node by walking
   a "logical children" array stored on each node under a `Symbol`, in `LogicalElements.ts`. `UpdateText` does
   `textNode.textContent = ...` on the node it finds at that sibling index. The mirror holds node identities, not
   content, and `toLogicalElement` insists that an element it adopts starts empty.
7. **Events render twice by design.** `ComponentBase` implements `IHandleEvent.HandleEventAsync` as: run the
   callback, call `StateHasChanged`, and if the callback returned an unfinished task, call it again when the task
   ends. That is the double draw the audit found in operations. A component that implements `IHandleEvent` itself
   replaces this behaviour.

## What is sealed off

- `RenderBatchBuilder` and `RenderTreeDiffBuilder` are internal. No code outside Blazor can put an edit into a
  batch; every edit is the output of a diff.
- `AddToRenderQueue` is internal and runs at once. Blazor cannot be asked to wait and draw later.
- The JavaScript applier only accepts whole batches through `Blazor._internal.renderBatch`.

So "bypass the diff but use Blazor's DOM applier" is not possible. Either the diff runs, or Astra touches the DOM
itself.

## What is open

- `Renderer` is a public abstract class. `RenderBatch`, `RenderTreeFrame`, `RenderTreeEdit` are public structs.
  A subclass gets every batch in `UpdateDisplayAsync` and can draw it anywhere. This is how bUnit tests
  components and how .NET MAUI Blazor Hybrid renders into a WebView.
- `IComponent` is two methods: `Attach(RenderHandle)` and `SetParametersAsync`. A component need not be a
  `ComponentBase`. It can call `RenderHandle.Render` with any fragment, whenever it wants.
- `IHandleEvent` lets a component decide what happens after its own UI events.
- `RenderHandle.Dispatcher` is public. `Dispatcher.InvokeAsync` runs the work inline when called from the
  render thread, and queues it otherwise, so a write from any thread can reach the renderer safely.
- `ElementReference` resolves in JavaScript through `document.querySelector("[_bl_<id>]")` per call.
- WebAssembly apps can declare their own `[JSImport]` methods, which are synchronous, in-process, and AOT
  friendly. Server apps only have `IJSRuntime`, one SignalR message per call.

## Three levers

In order of how much they fight Blazor.

### Lever 1: make the unit of diff tiny

A leaf that is an `IComponent`, not a `ComponentBase`, showing one query result. When the result changes, the
leaf calls `RenderHandle.Render(builder => builder.AddContent(0, value))`. The diff is one frame against one
frame. The parent never renders.

```razor
<p class="count"><Show Query="CountQuery[SpaceId]" /></p>
```

- Works the same on WebAssembly and Server, through Blazor's own path, nothing patched.
- Cost: one `ComponentState` per leaf, which holds two `RenderTreeBuilder`s. Fine for hundreds, worth measuring
  for thousands of cells.
- Because a query handle is not a known immutable type, every render of the parent calls `SetParametersAsync` on
  every leaf. The leaf compares the handle with the one it has and does nothing when it is the same. That
  comparison is the whole cost of a parent render for the leaf.

### Lever 2: patch the DOM directly

Render a placeholder once and never change its frames:

```razor
<p class="count"><span data-astra="@slot"></span></p>
```

The text frame inside the span is constant, so the diff never emits an edit for it. Astra writes the value with
its own JavaScript, `setText(slot, value)`, when the value changes. This is safe on three conditions the source
confirms:

- The diff compares frames, not the DOM, so a text node Astra changed is invisible to it as long as the frame
  stays the same string.
- JavaScript tracks the node by identity in the logical children array, and `textContent` does not change the
  identity.
- The element must have no children that Blazor rendered, because `toLogicalElement` adopts elements empty and
  the mirror would diverge from the DOM.

And it costs:

- A JavaScript call per write. On WebAssembly through `[JSImport]` that is microseconds and synchronous. On
  Server it is a SignalR message, the same class of cost as a render batch, so lever 2 gains nothing there and
  Astra would fall back to lever 1.
- Re-binding when the component is disposed and made again, in `OnAfterRender`.
- Only text, attributes, classes and styles. Lists, conditionals and child components stay with Blazor, because
  they change the tree shape and the mirror must know.
- Writes should be batched and sent as one call per tick, which Astra has to do itself, since Blazor does not.

Lever 2 is what makes a value feel live: a timer, a progress bar, a cursor, a counter under a slider. It is not
what makes a page fast. Pages are slow because big components draw when nothing changed, and lever 0 already
stops that.

### Lever 3: a custom renderer

Astra as a `Renderer` subclass, receiving batches and drawing them onto an AstraVisual board, or onto its own
DOM applier. Real, and the far end. It does not give finer updates, because the diff that feeds it is still
per component and internal. It gives a different target. It belongs in the course as the proof that Astra is an
engine, not in the next step.

## What this means for `[Mutable]`, `[Query]` and `[OnEvent]`

- A `[Mutable]` setter or a query change marks the component dirty; it must not draw. Blazor renders the moment
  it is asked, so Astra does the batching itself: a flush at the end of each bus delivery and each UI event,
  which covers every write Pace makes, and a posted continuation on the `Dispatcher` for writes that come from
  elsewhere, such as a timer.
- `AstraComponent` implements `IHandleEvent` itself, so a UI event draws once after the handler, and once more
  only if something the component shows changed during the awaited part. The double draw stops without changing
  the rule that a plain field written in a click still draws.
- `[OnEvent]` handlers return `void` and never ask for a draw. The handler that returns at a guard, the case in
  `redraw.md`, draws nothing because it set nothing.

## Recommendation

Lever 0, the whole-component gate, first: `AstraComponent` draws after an event only when a `[Mutable]` or a
query it shows changed. It is what removes the audit's findings. Then lever 1 as the fine-grained form, because
it is pure Blazor and works everywhere. Lever 2 as a measured spike on WebAssembly, with one component that shows
a live value both ways and numbers next to it, before deciding whether it earns a place in the library. Lever 3
stays a sentence in lesson 1 until there is a reason.
