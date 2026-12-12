# Queries, the read side

The question for after phase 4: should the core have a cached, event-invalidated read, beside the operation?

## What a read is today

A read is an `[Operation]`, usually with `KeepData` so the old value stays on screen while a new one loads. Its state
lives in the component instance that declared it. Two components that read the same thing make two requests, and a
component that is rebuilt makes its request again.

`SpaceLayout.razor` opens a space like this (abridged from lines 298 to 354):

```csharp
[Operation]
private async Task<Outcome<Opened, SpaceNotFound, NotOwned>> Load(CancellationToken ct)
{
    var read = await Spaces.GetSpace(SpaceId, ct);
    ...
    var courses = await Courses.GetCourses(space.CourseIds, ct).ToListAsync(ct);
    return new Opened(space, courses);
}

[Operation(Keyed = true, KeepData = true)]
private Task<Outcome<int, SpaceNotFound>> CountVisuals(Guid spaceId, CancellationToken ct)
    => SpaceItems.CountItems(spaceId, new SpaceItemParameters(Kind: SpaceItemKind.Visual), ct);

// CountDocuments, CountNotes, CountMade, CountProjects follow the same shape.
```

The sidebar entry for the same space, `SpaceTreeItems.razor:63`, counts the same items with its own operations:

```csharp
[Operation(Keyed = true, KeepData = true)]
private Task<Outcome<int, SpaceNotFound>> CountItems(SpaceItemKind kind, CancellationToken ct)
    => SpaceItems.CountItems(SpaceId, new SpaceItemParameters(Kind: kind), ct);
```

And the sidebar is mounted twice, in the desktop sidebar and in the mobile drawer (`AppShell.razor:106` and
`:137`). So opening one space counts its visuals three times, with three requests, three states and three loading
indicators that may disagree for a moment.

`Spaces.GetSpace` is called from eleven files for the same reason: each page or layout needs the space and has no
way to ask whether somebody already has it.

| Open a space with five courses, desktop | Requests |
|---|---|
| Today | about 39 |

## What a query would be

A query is a read with a key, a cache and a list of events that make it stale.

```csharp
[Query(InvalidateOn = [typeof(SpaceChanged), typeof(SpacesChanged)])]
private Task<Outcome<SpaceDto, SpaceNotFound>> ReadSpace(Guid spaceId, CancellationToken ct)
    => Spaces.GetSpace(spaceId, ct);
```

The generator writes `ReadSpaceQuery[spaceId]`, with the same face as an operation state: `IsLoading`,
`IsSucceeded(out SpaceDto space)`, `IsFailed(out SpaceNotFound _)`, `IsStale`. The markup reads it the way it reads
`LoadOp` today. The difference is where the value lives.

### The cache

The value lives in a `QueryCache`, one per scope, registered by `AddAstra()`: one per tab on WebAssembly, one per
circuit on Blazor Server. An entry is keyed by the query and its arguments. `Guid`, strings, enums and records
compare by value, so `ReadSpaceQuery[spaceId]` from two components is the same key.

When a component asks for a key:

- **Nobody has it.** One request goes out. The entry is loading.
- **Somebody is loading it.** No second request. Both components await the same run.
- **It is cached and fresh.** The value is returned at once, with no request.
- **It is cached and stale.** The value is returned at once and a refresh goes out. When it lands, every component
  showing the key redraws. This is `KeepData` across components.

An entry becomes stale when an event in `InvalidateOn` is published, when `Fresh` milliseconds have passed if the
attribute sets one, or when the code calls `ReadSpaceQuery[spaceId].Invalidate()`. A stale entry nobody is showing
is dropped. The cache is bounded by a count, oldest first.

### The same space, with queries

```csharp
// In SpaceLayout and in SpaceTreeItems alike:
[Query(InvalidateOn = [typeof(SpaceItemAdded), typeof(SpaceItemRemoved)])]
private Task<Outcome<int, SpaceNotFound>> CountItems(Guid spaceId, SpaceItemKind kind, CancellationToken ct)
    => SpaceItems.CountItems(spaceId, new SpaceItemParameters(Kind: kind), ct);
```

Three components ask `CountItemsQuery[(spaceId, SpaceItemKind.Visual)]`. One request goes out. When an item is
added, the event marks the key stale, the components showing it refresh once, and all three agree.

| Open a space with five courses, desktop | Requests |
|---|---|
| Today | about 39 |
| With queries, same endpoints | about 30 |

The nine that go away are the sidebar's second copy and the counts the layout and the sidebar both made. The twenty
that remain are the per-course reads on the overview tab, which need a batch endpoint on the Pace side. A query cache
removes the repeats; it does not change what one page asks for.

## Where the method lives

Two components share a key only when they declare the same query. In the example above the key includes the method,
so `SpaceLayout.CountItems` and `SpaceTreeItems.CountItems` would be two queries unless the method is in one place.

The clean answer is a store. `AstraStore` already exists for state shared by components, and a `[Query]` on a store
method is shared by everyone who injects the store:

```csharp
public sealed partial class SpaceReads(ISpaces spaces, ISpaceItems items) : AstraStore
{
    [Query(InvalidateOn = [typeof(SpaceChanged), typeof(SpacesChanged)])]
    private Task<Outcome<SpaceDto, SpaceNotFound>> ReadSpace(Guid spaceId, CancellationToken ct)
        => spaces.GetSpace(spaceId, ct);
}
```

```razor
@inject SpaceReads Reads

@if (Reads.ReadSpaceQuery[SpaceId].IsSucceeded(out var space))
{
    <h1>@space.Title</h1>
}
```

A `[Query]` on a component still works, keyed by the component type, so the two mounted sidebars share one entry.
That is the smaller win, and it costs nothing extra.

## What it costs

- A new attribute and a generated member, which grows the public shape. It is additive, so Pace keeps compiling.
- A cache that holds values until they are dropped, bounded by count. A stale value can be on screen for the length of
  one refresh, which is what `KeepData` already allows.
- The generator has to emit a key from the arguments, and the runtime has to hold one state per key that several
  components observe. `OperationSet<TKey, T>` is most of that already.
- Invalidation by event depends on the events being published. Pace publishes `SpacesChanged` and friends after its
  writes today, so that is in place.

## What it does not do

It does not batch. A page that asks for four things per course still asks four times per course. It does not persist
across reloads. It does not replace operations: a write stays an operation, and the event it emits is what makes the
queries stale.

## Recommendation

In the core, after operations, built on `OperationState` and `OperationSet`, with the store as the shared home and
the component as the local one. It is the one piece in this plan with a number attached, and the number comes from
the page Pace opens most.
