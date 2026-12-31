using System.Collections.Immutable;
using MahjongCodex.Desktop.Presentation;

namespace MahjongCodex.App.Demo;

// Offline projection only. Annotation strings are never game actions or live advice.
public sealed record DemoNote(long Seq, string Kind, string Text, string? Akagi, string? Codex, string? Actual);
public sealed record DemoTurn(long Seq, HistoryEntry Entry, ImmutableArray<DemoNote> Notes);
public sealed record DemoHand(string Label, ImmutableArray<DemoTurn> Turns, string Settlement,
    ImmutableArray<int> ScoresAfter, ImmutableArray<DemoNote> Notes);
public sealed record DemoMatch(string Id, string Title, string Format, string Theme,
    ImmutableArray<DemoHand> Hands, ImmutableArray<int> FinalScores, int EventCount);
