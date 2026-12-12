using Astra.Analyzers;

namespace Astra.Tests;

public class QueryAnalyzerTests
{
    const string Header = """
        using System.Collections.Generic;
        using System.Threading;
        using System.Threading.Tasks;
        using Astra.Operations;

        record Note(string Title);
        record NoteFilter(string? Search);

        class Page
        {
        """;

    static Task<string[]> Run(string method) => AnalyzerRun.Ids<QueryAnalyzer>($"{Header}\n{method}\n}}");

    [Fact]
    public async Task A_query_with_only_a_token_is_fine()
        => Assert.Empty(await Run("[Query] Task<List<Note>> GetNotes(CancellationToken token) => null!;"));

    [Fact]
    public async Task A_query_with_arguments_and_then_a_token_is_fine()
        => Assert.Empty(await Run("[Query] Task<List<Note>> GetNotes(NoteFilter filter, int page, CancellationToken token) => null!;"));

    [Fact]
    public async Task An_async_query_is_fine()
        => Assert.Empty(await Run("[Query] async Task<Note> GetNote(CancellationToken token) { await Task.Delay(1, token); return new Note(\"\"); }"));

    [Fact]
    public async Task A_method_without_the_attribute_is_never_reported()
        => Assert.Empty(await Run("List<Note> GetNotes(NoteFilter filter) => null!;"));

    [Fact]
    public async Task A_query_that_returns_a_plain_value_is_reported()
        => Assert.Equal(["ASTRA008"], await Run("[Query] List<Note> GetNotes(CancellationToken token) => null!;"));

    [Fact]
    public async Task A_query_that_returns_a_task_without_a_value_is_reported()
        => Assert.Equal(["ASTRA008"], await Run("[Query] Task GetNotes(CancellationToken token) => Task.CompletedTask;"));

    [Fact]
    public async Task A_query_that_returns_a_value_task_is_reported()
        => Assert.Equal(["ASTRA008"], await Run("[Query] ValueTask<Note> GetNote(CancellationToken token) => default;"));

    [Fact]
    public async Task A_query_without_a_token_is_reported()
        => Assert.Equal(["ASTRA009"], await Run("[Query] Task<List<Note>> GetNotes(NoteFilter filter) => null!;"));

    [Fact]
    public async Task A_query_with_no_parameters_is_reported()
        => Assert.Equal(["ASTRA009"], await Run("[Query] Task<List<Note>> GetNotes() => null!;"));

    [Fact]
    public async Task A_query_with_the_token_before_an_argument_is_reported()
        => Assert.Equal(["ASTRA009"], await Run("[Query] Task<List<Note>> GetNotes(CancellationToken token, NoteFilter filter) => null!;"));

    [Fact]
    public async Task A_query_with_two_tokens_is_reported()
        => Assert.Equal(["ASTRA009"], await Run("[Query] Task<List<Note>> GetNotes(CancellationToken first, CancellationToken second) => null!;"));

    [Fact]
    public async Task A_query_with_both_mistakes_gets_both_reports()
        => Assert.Equal(["ASTRA008", "ASTRA009"], await Run("[Query] List<Note> GetNotes() => null!;"));
}
