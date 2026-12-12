// The library side: the handle types the generated code uses, as signatures with the rule each one keeps.
// Bodies are left out on purpose. This is the surface to argue about.
//
// The shape is flags, not one exclusive state, because for a query the overlaps are the useful cases: loading
// with the old data still shown, or faulted with the old data still shown. Each flag carries the proof the
// compiler needs, so a page reads .Data after IsSucceeded with no pattern and no null check.

#nullable enable

using System.Diagnostics.CodeAnalysis;

namespace Astra.Operations;

/// <summary>
/// Marks a case of a union as a failure the method returned on purpose. The generator reads it at compile time:
/// in <c>Outcome&lt;Course, NameTaken, Forbidden&gt;</c> the one case without it is Data, the rest arrive in Failure.
/// </summary>
public interface IFailure;

/// <summary>Where a cached entry lives.</summary>
public enum CacheType
{
    /// <summary>A dictionary in the scope. Gone on reload.</summary>
    InMemory,
    /// <summary>The browser's localStorage, through JSON. Survives reload. Needs the type in the app's JsonSerializerContext.</summary>
    LocalStorage,
}

/// <summary>
/// Put on a [Query] method to make its result an entry of <see cref="AstraCaching"/>. Without it a query is a
/// plain read that keeps nothing when its page leaves.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class CacheAttribute : Attribute
{
    /// <summary>The entry's name. Defaults to the method. Written out, the app can invalidate it by name from anywhere.</summary>
    public string? Key { get; set; }
    public CacheType Type { get; set; } = CacheType.InMemory;
}

/// <summary>What a read of the cache gives back: whether there was an entry, and the value when there was.</summary>
public readonly struct Cached<TValue>
{
    [MemberNotNullWhen(true, nameof(Value))]
    public bool Found { get; }
    public TValue? Value { get; }
}

/// <summary>
/// A key the app declares once, with the entry's type and where it lives. Everything after that takes the key.
/// </summary>
public sealed class CacheKey<TValue>(string name, CacheType type = CacheType.InMemory)
{
    public string Name => name;
    public CacheType Type => type;
}

/// <summary>
/// The one owner of cached entries, scoped, registered by AddAstra(). It knows how each entry is stored and
/// tells every handle on a key when the entry moves. A handle's Invalidate and Set are calls into here.
/// </summary>
public sealed class AstraCaching
{
    // Everything here is async because LocalStorage is only reachable through JavaScript, a round trip on
    // Server. InMemory completes synchronously inside the ValueTask.

    /// <summary>
    /// Puts a value in under a typed key, in the storage the key names. True when it is stored. False when the
    /// storage refused it, localStorage full or blocked, or JSON could not write the value; the exception goes
    /// to the error sink. InMemory always returns true. Handles on that key draw their readers either way.
    /// </summary>
    public ValueTask<bool> Set<TValue>(CacheKey<TValue> key, TValue value) => throw null!;

    /// <summary>
    /// Reads a typed key. Found is false when nothing is there or the entry could not be read, with the
    /// exception sent to the error sink. A plain read: it registers no reader.
    /// </summary>
    public ValueTask<Cached<TValue>> Get<TValue>(CacheKey<TValue> key) => throw null!;

    /// <summary>Drops a typed key's entry.</summary>
    public ValueTask Invalidate<TValue>(CacheKey<TValue> key) => throw null!;

    /// <summary>Drops the entry named in a [Cache] attribute, or every argument of a keyed one. Handles with readers refetch; the rest forget.</summary>
    public ValueTask Invalidate(string key) => throw null!;

    /// <summary>Drops one argument of a keyed [Cache] entry.</summary>
    public ValueTask Invalidate<TKey>(string key, TKey argument) where TKey : notnull => throw null!;

    /// <summary>Puts a value in under a [Cache] attribute's key, without a fetch, for an event that carries it. Readers draw.</summary>
    public ValueTask<bool> Set<TValue>(string key, TValue value) => throw null!;

    // Decision 20, as built: a handle with [Cache] watches its entry here when the store is made, saying where
    // the entry lives and which keyed entry it is an argument of. Set and Invalidate, typed or by name, tell
    // every watcher of the names they touched; a watcher reads the entry back, or fetches again when its page is
    // on screen, or forgets. Invalidate(string) also drops the argument entries it knows of. Arguments an earlier
    // session wrote to localStorage and this one never read are not known and stay until a version change.
    // Decision 14: every stored key is prefixed with a version given once to AddAstra(), so a LocalStorage entry
    // from an older build is never read by a newer one. As built: AddAstra(SampleJson.Default, version: "1")
    // registers a LocalStorageSettings(Json, Version); the service reaches localStorage through IJSRuntime by
    // name, localStorage.setItem and getItem, so the library ships no JavaScript file. A LocalStorage key used
    // with no settings, or with a type missing from the context, throws: that is a bug in the app, not a storage
    // failure. Open: an Expires on the attribute as well.
}

/// <summary>
/// One shared read. Any number of components may read it; one fetch runs for all of them.
/// </summary>
public sealed class Query<TResult>
{
    /// <summary>A query built by hand, with the method that fetches.</summary>
    public Query(Func<CancellationToken, Task<TResult>> fetch) { }

    /// <summary>
    /// A query on a generated store. It has no method yet: the component that declares the method provides it
    /// while it is on screen, and the name, "Courses.GetCourses", is for the message when nothing does.
    /// </summary>
    public Query(string name) { }

    // Decision 18, as built: the store is made by DI with no page, so the handle cannot take the method in its
    // constructor. The generated AstraAttach in the page, through IAstraAttachable, calls Provide with the method
    // when the page appears, and AstraDetach calls Unprovide when it leaves; AstraComponent calls both. Registration is one
    // generated AddAstraStores() for the project, listing every store, instead of one AddXStore() per page.

    /// <summary>Gives the query its method.</summary>
    public void Provide(Func<CancellationToken, Task<TResult>> fetch) { }

    /// <summary>Takes it back and forgets everything, cancelling a running fetch: without [Cache] a query keeps nothing past its page.</summary>
    public void Unprovide() { }

    // Decision 8: reading any of these inside a render does two things. It starts the first fetch if the query
    // has never run, and it registers the rendering component as a reader, so it is drawn once when the fetch
    // ends. The alternative is explicit: nothing happens until Execute(), and the page says Watch(query) once.

    /// <summary>True from the start of a fetch to its end. The last Data and Exception stay readable meanwhile.</summary>
    public bool IsLoading { get; }

    /// <summary>True once a fetch has returned, and until Invalidate forgets it. Data is then not null.</summary>
    [MemberNotNullWhen(true, nameof(Data))]
    public bool IsSucceeded { get; }

    /// <summary>What the last fetch returned. Null before the first one.</summary>
    public TResult? Data { get; }

    /// <summary>True when the last fetch threw. Exception is then not null. Cleared when a new fetch starts.</summary>
    [MemberNotNullWhen(true, nameof(Exception))]
    public bool IsFaulted { get; }

    /// <summary>The throw nobody planned for: network, a 500, a bug. Never a failure the method returned.</summary>
    public Exception? Exception { get; }

    /// <summary>Fetches again, now, even if data is present. Two calls while one runs share the same run.</summary>
    public Task Execute() => throw null!;

    /// <summary>Stops the running fetch. Data and Exception stay what they were.</summary>
    public void Cancel() { }

    /// <summary>
    /// Marks the data stale. If the query has readers, it fetches again at once, with the old Data still shown.
    /// If it has none, it only forgets, and the next reader starts a fetch. This is what [OnEvent] handlers call.
    /// A call into AstraCaching when the query is cached, so it is async for the same reason.
    /// </summary>
    public ValueTask Invalidate() => throw null!;

    /// <summary>Replaces the data without a fetch, for an event that carries the new value.</summary>
    public ValueTask Set(TResult value) => throw null!;
}

/// <summary>
/// One shared read per argument. The indexer gives the Query for that argument, making it the first time. As
/// built, the generated store has both: Store.GetCourseDetailEntries, this type, for Provide, Invalidate(id) and
/// InvalidateAll, and the method Store.GetCourseDetail(id), which is GetCourseDetailEntries[id]. Two or more
/// parameters are a named tuple underneath, (Guid courseId, SpaceItemKind kind), and the generated Provide
/// unpacks it. With [Cache] every argument is its own entry named key/argument under the attribute's key.
/// </summary>
public sealed class Query<TKey, TResult> where TKey : notnull
{
    public Query(string name) { }
    public Query(string name, AstraCaching caching, CacheKey<TResult> key) { }

    public Query<TResult> this[TKey key] => throw null!;

    public void Provide(Func<TKey, CancellationToken, Task<TResult>> fetch) { }
    public void Unprovide() { }

    /// <summary>Invalidates one argument, see <see cref="Query{TResult}.Invalidate"/>.</summary>
    public ValueTask Invalidate(TKey key) => throw null!;

    /// <summary>Invalidates every argument: through the service when cached, so other handles on the key follow.</summary>
    public ValueTask InvalidateAll() => throw null!;

    // Decision 9: entries nobody reads any more are dropped after a short while, so a list of a thousand rows
    // does not keep a thousand details forever. The window is one number on AddAstra(). The alternative is
    // keeping everything until the scope ends.
}

/// <summary>
/// One change that returns nothing. Never cached, never shared between inputs.
/// </summary>
public sealed class Command<TInput>
{
    public Command(Func<TInput, CancellationToken, Task> run) { }

    public bool IsRunning { get; }

    /// <summary>True once a run has ended well, until the next Execute.</summary>
    public bool IsSucceeded { get; }

    [MemberNotNullWhen(true, nameof(Exception))]
    public bool IsFaulted { get; }
    public Exception? Exception { get; }

    // Decision 10: a second Execute while one runs is ignored, which is what every button in Pace wants
    // (IgnoreWhileRunning in the old Astra). The alternative is a replace, cancelling the first.
    // As built: src/AstraBlazor/Operations/Command.cs, this shape exactly, made by hand in the sample's
    // NoteEditor. Nothing throws out of Execute; a throw ends in Exception. No retries: the old Astra retried a
    // fault a given number of times, and that is left out until a page needs it.
    public Task Execute(TInput input) => throw null!;

    public void Cancel() { }
}

/// <summary>
/// One change that returns a value. The generator picks this one for a method returning <c>Task&lt;TResult&gt;</c>.
/// </summary>
public sealed class Command<TInput, TResult>
{
    public Command(Func<TInput, CancellationToken, Task<TResult>> run) { }

    public bool IsRunning { get; }

    [MemberNotNullWhen(true, nameof(Data))]
    public bool IsSucceeded { get; }
    public TResult? Data { get; }

    [MemberNotNullWhen(true, nameof(Exception))]
    public bool IsFaulted { get; }
    public Exception? Exception { get; }

    public Task Execute(TInput input) => throw null!;
    public void Cancel() { }
}

/// <summary>
/// One change that can fail on purpose. The generator picks this one for a method returning a union with
/// <see cref="IFailure"/> cases, and writes the split: the run delegate it hands over unwraps the union's Value,
/// which is Data or an IFailure. A failure is an answer: it is never retried and never reported as an error. A fault is
/// a throw: it is retried and reported.
/// </summary>
public sealed class FailingCommand<TInput, TResult>
{
    public FailingCommand(Func<TInput, CancellationToken, Task<object?>> run) { }

    public bool IsRunning { get; }

    [MemberNotNullWhen(true, nameof(Data))]
    public bool IsSucceeded { get; }
    public TResult? Data { get; }

    [MemberNotNullWhen(true, nameof(Failure))]
    public bool IsFailed { get; }
    public IFailure? Failure { get; }

    [MemberNotNullWhen(true, nameof(Exception))]
    public bool IsFaulted { get; }
    public Exception? Exception { get; }

    public Task Execute(TInput input) => throw null!;
    public void Cancel() { }
}
