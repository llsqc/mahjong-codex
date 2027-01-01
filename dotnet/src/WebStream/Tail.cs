using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using MahjongCodex.Domain;

namespace MahjongCodex.WebStream;

/// <summary>Single-consumer reader. Construction fixes the history boundary before the first poll.</summary>
public sealed class Tail : IWebTail
{
    private const int Limit = 64 * 1024;
    private readonly SessionFile source;
    private readonly byte[] pending = new byte[Limit];
    private readonly byte[] block = new byte[Limit];
    private SessionFile.Identity? identity;
    private byte[]? digest;
    private long size, history, offset, seq, epoch = 1;
    private int length;
    private int? seat;
    private bool skip, lost, initialFailure, closed;
    public Guid FirstGameKey { get; private set; }

    public Tail(string path) : this(new SessionFile(path)) { }

    /// <summary>One explicitly selected practice file. Ignore prior events and any unfinished old line.</summary>
    public static Tail BindPractice(string path) => new(SessionFile.SelectPractice(path), true);

    internal Tail(SessionFile source, bool appendOnly = false)
    {
        this.source = source;
        try
        {
            using var file = source.Open(out var id);
            size = history = file.Length;
            digest = Anchor(file, size);
            identity = id;
            if (appendOnly && size > 0)
            {
                offset = size;
                file.Position = size - 1;
                skip = file.ReadByte() != '\n';
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (source.Selected) throw new IOException("stale");
            initialFailure = true;
        }
    }

    private static byte[] Anchor(FileStream file, long end)
    {
        Span<byte> bytes = stackalloc byte[(int)Math.Min(4096, end)];
        file.Position = end - bytes.Length;
        file.ReadExactly(bytes);
        return SHA256.HashData(bytes);
    }

    private void Clear()
    {
        identity = null;
        size = history = offset = length = 0;
        skip = false;
        seat = null;
        Array.Clear(pending);
        Array.Clear(block);
    }

    private WebRow Reset(TimeSpan now, string reason)
    {
        seq = 1;
        seat = null;
        return new(RowKind.Reset, ++epoch, seq, now, false, JsonSerializer.SerializeToElement(new { reason }));
    }

    private void Consume(ReadOnlySpan<byte> bytes, TimeSpan now, ImmutableArray<WebRow>.Builder rows)
    {
        while (!bytes.IsEmpty)
        {
            int newline = bytes.IndexOf((byte)'\n');
            int count = newline < 0 ? bytes.Length : newline;
            bool live = offset - length >= history;
            if (!skip)
            {
                if (length + count > Limit)
                {
                    skip = true;
                    length = 0;
                    rows.Add(Reset(now, "oversize"));
                }
                else
                {
                    bytes[..count].CopyTo(pending.AsSpan(length));
                    length += count;
                }
            }
            offset += count;
            if (newline < 0) return;
            offset++;
            bytes = bytes[(newline + 1)..];
            if (skip)
            {
                skip = false;
                continue;
            }
            try
            {
                if (Projection.Parse(pending.AsMemory(0, length), ref seat) is { } item)
                {
                    if (live && source.Selected && FirstGameKey == Guid.Empty && item.Kind == RowKind.MjaiEvent &&
                        item.Data.GetProperty("event").GetProperty("type").GetString()=="start_game")
                        FirstGameKey = source.GameKey(offset - length - 1, item.Data);
                    rows.Add(new(item.Kind, epoch, ++seq, now, live, item.Data));
                }
            }
            catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException
                or FormatException or ArgumentException or OverflowException)
            {
                rows.Add(Reset(now, "invalid"));
            }
            length = 0;
        }
    }

    public ValueTask<ImmutableArray<WebRow>> PollAsync(TimeSpan now, CancellationToken cancellationToken)
    {
        if (closed) return new(ImmutableArray<WebRow>.Empty);
        cancellationToken.ThrowIfCancellationRequested();
        var rows = ImmutableArray.CreateBuilder<WebRow>();
        long originalEpoch = epoch;
        try
        {
            if (initialFailure) rows.Add(Reset(now, "unreadable"));
            initialFailure = false;
            using var file = source.Open(out var id);
            long end = file.Length;
            if (identity != null)
            {
                string? reason = id != identity ? "replaced"
                    : end < size || !Anchor(file, size).AsSpan().SequenceEqual(digest) ? "truncated" : null;
                if (reason != null)
                {
                    if (source.Selected) throw new IOException();
                    Clear();
                    rows.Add(Reset(now, reason));
                }
            }
            if (identity == null) history = end;
            var anchor = Anchor(file, end);
            file.Position = offset;
            while (offset < end)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int count = (int)Math.Min(Limit, end - offset);
                file.ReadExactly(block.AsSpan(0, count));
                Consume(block.AsSpan(0, count), now, rows);
            }

            // Check the selected name again before publishing any part of this batch.
            using var check = source.Open(out var current);
            if (current != id || !Anchor(check, end).AsSpan().SequenceEqual(anchor)) throw new IOException();
            cancellationToken.ThrowIfCancellationRequested();
            identity = id;
            size = end;
            digest = anchor;
            lost = false;
            return new(rows.ToImmutable());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
            or OperationCanceledException)
        {
            Clear();
            epoch = originalEpoch;
            if (e is OperationCanceledException)
            {
                if (source.Selected) source.Retire();
                initialFailure = !lost;
                throw;
            }
            if (source.Selected)
            {
                source.Retire();
                closed = true;
            }
            if (lost) return new(ImmutableArray<WebRow>.Empty);
            lost = true;
            return new(ImmutableArray.Create(Reset(now, "unreadable")));
        }
    }

    public ValueTask DisposeAsync()
    {
        closed = true;
        Clear();
        return ValueTask.CompletedTask;
    }
}
