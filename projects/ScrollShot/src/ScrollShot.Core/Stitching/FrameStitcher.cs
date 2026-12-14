using ScrollShot.Core.Capture;

namespace ScrollShot.Core.Stitching;

public enum AddOutcome
{
    /// <summary>The frame is kept and will be part of the result.</summary>
    Kept,
    /// <summary>The frame shows nothing outside what is already covered (no scroll, or scrolled back over seen content). Cleared.</summary>
    NoNewContent,
    /// <summary>The frame adds less than the minimum. Held as a tail candidate; used at the end only if nothing better arrives.</summary>
    TooLittleNewContent,
    /// <summary>No vertical overlap with the last kept frame (scrolled more than a screen, or the content changed). Cleared.</summary>
    NoOverlap,
    /// <summary>The frame size differs from the first frame. Cleared.</summary>
    SizeMismatch,
}

/// <summary>
/// Frame selection and stitching (spec items 4, 6). Frames arrive one per scroll burst. Each new frame is matched to the last
/// kept frame by vertical overlap using exact row hashes; the wheel direction is not used, so scrolling up and down both work.
/// Rows that are identical at the same screen position in both frames (sticky header, sticky footer) are detected and
/// excluded from matching, and are drawn once in the result. Lazy loading is tolerated: a small share of changed rows in the
/// overlap does not break the match. Pixels live in memory only; <see cref="Clear"/> zeroes every frame still held.
/// </summary>
public sealed class FrameStitcher
{
    /// <summary>Share of the screen height a frame must add to be kept ("about one screen" of new content, lenient).</summary>
    public const double DefaultMinNewFraction = 0.5;

    /// <summary>At least this share of the informative (non-uniform) overlap rows must match for a shift to be accepted.</summary>
    public const double MatchShare = 0.9;

    private sealed class Entry
    {
        public required Frame Frame { get; init; }
        public required ulong[] Hashes { get; init; }
        public required bool[] Uniform { get; init; }
        public int Offset { get; set; }          // document row of the frame's top row, relative to the first frame
        public int Header { get; set; }          // static rows at the top, measured against the previous kept frame
        public int Footer { get; set; }
        public int End => Offset + Frame.Height;
    }

    private readonly double _minNewFraction;
    private readonly List<Entry> _kept = new();
    private Entry? _tail;
    private int _minOffset, _maxEnd;

    public FrameStitcher(double minNewFraction = DefaultMinNewFraction) => _minNewFraction = minNewFraction;

    public int KeptCount => _kept.Count;
    public bool HasTail => _tail != null;

    /// <summary>Offset (document rows, relative to frame 1) of each kept frame, in the order they were kept. For tests and logs.</summary>
    public IReadOnlyList<int> KeptOffsets => _kept.Select(e => e.Offset).ToArray();

    /// <summary>Takes ownership of the frame. Frames that are not kept are cleared here.</summary>
    public AddOutcome Add(Frame frame)
    {
        var entry = Hash(frame);
        if (_kept.Count == 0)
        {
            _kept.Add(entry);
            _minOffset = 0;
            _maxEnd = frame.Height;
            return AddOutcome.Kept;
        }

        var last = _kept[^1];
        if (frame.Width != last.Frame.Width || frame.Height != last.Frame.Height)
        {
            frame.Clear();
            return AddOutcome.SizeMismatch;
        }
        if (!TryFindShift(last, entry, out var shift, out var header, out var footer))
        {
            frame.Clear();
            return AddOutcome.NoOverlap;
        }

        entry.Offset = last.Offset + shift;
        entry.Header = header;
        entry.Footer = footer;
        var added = NewRows(entry);
        if (added <= 0)
        {
            frame.Clear();
            return AddOutcome.NoNewContent;
        }
        if (added < _minNewFraction * (frame.Height - header - footer))
        {
            ClearTail();
            _tail = entry;
            return AddOutcome.TooLittleNewContent;
        }

        ClearTail();
        _kept.Add(entry);
        _minOffset = Math.Min(_minOffset, entry.Offset);
        _maxEnd = Math.Max(_maxEnd, entry.End);
        return AddOutcome.Kept;
    }

    /// <summary>Stitches the kept frames (and the tail, if it still adds content) into one BGRA image. Null when there are no frames.</summary>
    public Frame? Build()
    {
        if (_kept.Count == 0) return null;
        var parts = new List<Entry>(_kept);
        if (_tail != null && NewRows(_tail) > 0) parts.Add(_tail);

        var width = parts[0].Frame.Width;
        var height = parts[0].Frame.Height;
        var top = parts.Min(p => p.Offset);
        var bottom = parts.Max(p => p.End);
        var total = bottom - top;

        // Static rows common to every consecutive pair; the minimum is safe because a real sticky header is part of every pair.
        var header = 0;
        var footer = 0;
        if (parts.Count > 1)
        {
            header = parts.Skip(1).Min(p => p.Header);
            footer = parts.Skip(1).Min(p => p.Footer);
        }

        var stride = width * 4;
        var pixels = new byte[checked(stride * total)];

        foreach (var p in parts)
            CopyRows(p, header, height - footer, top, pixels, stride);

        var first = parts.OrderBy(p => p.Offset).First();
        var lastPart = parts.OrderByDescending(p => p.End).First();
        if (header > 0) CopyRows(first, 0, header, top, pixels, stride);
        if (footer > 0) CopyRows(lastPart, height - footer, height, top, pixels, stride);

        return new Frame(width, total, pixels);
    }

    /// <summary>Zeroes and drops every frame held.</summary>
    public void Clear()
    {
        foreach (var e in _kept) e.Frame.Clear();
        _kept.Clear();
        ClearTail();
        _minOffset = _maxEnd = 0;
    }

    private void ClearTail()
    {
        _tail?.Frame.Clear();
        _tail = null;
    }

    private static void CopyRows(Entry e, int from, int to, int top, byte[] dest, int stride)
    {
        if (to <= from) return;
        Buffer.BlockCopy(e.Frame.Pixels, from * stride, dest, (e.Offset - top + from) * stride, (to - from) * stride);
    }

    /// <summary>Rows of the frame that lie outside the range already covered by kept frames.</summary>
    private int NewRows(Entry e)
    {
        var above = Math.Max(0, _minOffset - e.Offset);
        var below = Math.Max(0, e.End - _maxEnd);
        return Math.Min(e.Frame.Height, above + below);
    }

    private static Entry Hash(Frame frame)
    {
        var h = frame.Height;
        var w = frame.Width;
        var hashes = new ulong[h];
        var uniform = new bool[h];
        var pixels = frame.Pixels;
        for (var y = 0; y < h; y++)
        {
            var row = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(pixels.AsSpan(y * w * 4, w * 4));
            var hash = 14695981039346656037UL;
            var first = row[0];
            var same = true;
            foreach (var px in row)
            {
                hash = (hash ^ px) * 1099511628211UL;
                if (px != first) same = false;
            }
            hashes[y] = hash;
            uniform[y] = same;
        }
        return new Entry { Frame = frame, Hashes = hashes, Uniform = uniform };
    }

    /// <summary>
    /// Finds the vertical shift of <paramref name="cur"/> relative to <paramref name="last"/> (positive = scrolled down).
    /// Static top and bottom rows are measured first and left out of the search.
    /// </summary>
    private static bool TryFindShift(Entry last, Entry cur, out int shift, out int header, out int footer)
    {
        var height = cur.Frame.Height;
        shift = 0;
        header = 0;
        footer = 0;

        while (header < height && last.Hashes[header] == cur.Hashes[header]) header++;
        if (header == height) return true; // identical frames: no scroll
        while (footer < height - header && last.Hashes[height - 1 - footer] == cur.Hashes[height - 1 - footer]) footer++;

        var body = height - header - footer;
        var minOverlap = Math.Max(2, Math.Min(16, body / 4));
        var bestMatched = 0;
        var bestShift = 0;
        var found = false;

        for (var s = 1; s <= body - minOverlap; s++)
        {
            // Scrolled down by s: cur row y shows last row y + s. Scrolled up by s: cur row y + s shows last row y.
            for (var dir = 1; dir >= -1; dir -= 2)
            {
                var overlap = body - s;
                int informative = 0, matched = 0;
                for (var y = 0; y < overlap; y++)
                {
                    var curRow = header + (dir > 0 ? y : y + s);
                    var lastRow = header + (dir > 0 ? y + s : y);
                    if (cur.Uniform[curRow]) continue;
                    informative++;
                    if (cur.Hashes[curRow] == last.Hashes[lastRow]) matched++;
                }
                if (matched == 0 || matched < MatchShare * informative) continue;
                if (!found || matched > bestMatched)
                {
                    found = true;
                    bestMatched = matched;
                    bestShift = dir * s; // ties keep the smaller shift: s grows, and only a strictly better match replaces it
                }
            }
        }

        if (!found)
        {
            header = footer = 0;
            return false;
        }
        shift = bestShift;
        return true;
    }
}
