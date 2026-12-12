# Exact type or family dispatch

The question for step 1.1: when something publishes an event, who receives it?

## What the bus does today

The reference keeps handlers in a dictionary keyed by type and looks up exactly one entry:

```csharp
readonly Dictionary<Type, Delegate[]> handlers = [];

public async ValueTask Publish<TEvent>(TEvent @event)
{
    handlers.TryGetValue(typeof(TEvent), out var snapshot);
    ...
}
```

Publishing a `SpacesChanged` reaches the handlers that take a `SpacesChanged`, and nobody else. A handler that takes a
base record or an interface never runs, because no event is ever published as that type. `generator.md` lists this
under known limits: "the bus dispatches on exact type only".

## What Pace has

Ten events in `Pace.Client` end in `Changed`, and they are unrelated types:

```csharp
record CourseChanged(CourseDto Course)
record FriendsChanged
record LessonsChanged(Guid CourseId)
record NavigationChanged
record PersonalLessonsChanged(Guid CourseId)
record ProjectChanged(ProjectDto Project)
record ProjectsChanged(Guid SpaceId)
record SidebarChanged
record SpaceChanged(SpaceDto Space)
record SpacesChanged
```

Anything that wants to react to "something changed" has to name each one. `CourseLayout.razor:26` redraws on
`SidebarChanged` alone, and `AppShell.razor:14` lists two types in its `[RedrawOn]`. A store that wanted to record
every change, for an activity feed or a debug log, would need ten handlers that do the same thing.

## Option A: exact type, as today

Each handler names one concrete event. To listen to a family, write one handler per member:

```csharp
[OnEvent] private void OnSpaces(SpacesChanged _) => Reload();
[OnEvent] private void OnSpace(SpaceChanged _) => Reload();
[OnEvent] private void OnProjects(ProjectsChanged _) => Reload();
```

Simplest bus. One lookup per publish. The limit stays and is documented.

## Option B: family dispatch

An event reaches the handlers of its own type, of every base type it derives from, and of every interface it
implements. The library ships the rule and nothing else: no marker interface, no base event. What families exist,
and what they are called, is the app's decision. In Pace the events above could share a marker that Pace defines:

```csharp
// In Pace, not in Astra.
public interface IChanged;

public sealed record SpacesChanged : IChanged;
public sealed record SpaceChanged(SpaceDto Space) : IChanged;
public sealed record ProjectsChanged(Guid SpaceId) : IChanged;
```

and one handler listens to all of them:

```csharp
[OnEvent]
private void OnAnyChange(IChanged _) => Reload();
```

The same works with a base record, which also carries shared data:

```csharp
public abstract record SpaceItemEvent(Guid SpaceId);
public sealed record SpaceItemAdded(Guid SpaceId, Guid ItemId) : SpaceItemEvent(SpaceId);
public sealed record SpaceItemRemoved(Guid SpaceId, Guid ItemId) : SpaceItemEvent(SpaceId);

// The sidebar recounts the space on either, and never names the two.
[OnEvent]
private Task OnItems(SpaceItemEvent e) => Recount(e.SpaceId);
```

`[RedrawOn(typeof(IChanged))]` follows for free, since it is an `[OnEvent]` the generator writes.

### Where the family comes from: Program.cs, not reflection

The first draft of this plan worked the family out from the type itself, with `BaseType` and `GetInterfaces()` and a
trimmer annotation on `Publish<TEvent>` to keep it AOT-clean. That was dropped. The library is built with
`IsAotCompatible`, and the rule that came out of AstraVisual is that what the library needs to know about an app's
types is declared in Program.cs, typed, with a generator writing the same calls later. So the app says which
families its events belong to:

```csharp
// Program.cs, in Pace
builder.Services.AddAstra();
builder.Services.AddPaceEvents();

// Pace's own extension, by hand today, written by the generator later
public static class PaceEvents
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddPaceEvents()
        {
            services.AddEvent<ItemAdded, SpaceItemEvent>();
            services.AddEvent<ItemAdded, IChanged>();
            services.AddEvent<ItemRemoved, SpaceItemEvent>();
            services.AddEvent<SpacesChanged, IChanged>();
            return services;
        }
    }
}
```

`AddEvent<TEvent, TFamily>()` is constrained `where TEvent : TFamily`, so a pair that is not a real relationship is a
compile error. Each call adds an `EventRegistration(Type Event, Type Family)` to the services. An `EventCatalog`
built from those registrations holds, per event type, its families in registration order. The bus takes the catalog
and, at publish, delivers to the handlers of the event's own type first and then to the handlers of each family.

An event nobody registered reaches its own type only. There is no reflection anywhere, nothing for a trimmed build
to lose, and the whole rule is readable in Program.cs.

### What has to change elsewhere

- The generator's check that an `[OnEvent]` parameter is a usable event type has to accept interfaces and abstract
  records. The reference's ASTRA checks may refuse them today; that is read when the step comes.
- A later generator step writes the app's `AddXEvents()` from the records' declared bases and interfaces, which is
  the same move AstraVisual planned for its piece registrations.
- `docs/` gets a note that the known limit was removed and why.
- The public shape grows by `AddEvent`, `EventRegistration` and `EventCatalog`. Nothing moves.

## Decision

Option B, declared in Program.cs. Decided on 2026-10-28 and built in step 1.1. It removes a listed limit, it is what
the `Changed` events in Pace already want to be, and the family is a fact the app states rather than one the library
finds.
