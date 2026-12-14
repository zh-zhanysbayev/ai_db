using ScrollShot.Core.Capture;

namespace ScrollShot.Core.Stitching;

public enum AddOutcome
{
    /// <summary>The sample is kept: its new rows were appended to the stitched buffer.</summary>
    Kept,
    /// <summary>The sample shows nothing outside what is already covered (no scroll, or scrolled back over seen content). Cleared.</summary>
    NoNewContent,
    /// <summary>The sample adds less than the minimum. Held as a tail candidate; used at the end only if nothing better arrives.</summary>
    TooLittleNewContent,
    /// <summary>No vertical overlap with the last kept sample (scrolled more than a screen between samples, or the content changed). Cleared.</summary>
    NoOverlap,
    /// <summary>The sample size differs from the first frame. Cleared.</summary>
    SizeMismatch,
    /// <summary>Keeping the sample would push the stitched buffer over its memory cap. Cleared; the capture should end.</summary>
    MemoryCap,
}

/// <summary>The stitched image and what went into it.</summary>
/// <param name="Image">The stitched BGRA image. The receiver clears it.</param>
/// <param name="Kept">Kept samples (frame 1 included).</param>
/// <param name="TailUsed">1 when the tail sample was appended at the end, else 0.</param>
public sealed record StitchResult(Frame Image, int Kept, int TailUsed);

/// <summary>
/// Incremental stitching (spec items 4-6). Samples arrive many times per scroll burst. Each is matched to the last kept sample by
/// vertical overlap using exact row hashes (wheel direction is not used, so scrolling up and down both work). A sample is kept only
/// if it adds enough new rows; its rows are then appended to one growing buffer and the raw sample is dropped, so only the last kept
/// sample, one tail candidate and the buffer are in memory. The buffer never exceeds <c>capScreens</c> selection heights.
/// Rows identical at the same screen position in both samples (sticky header, sticky footer) are detected on the first scroll,
/// excluded from matching, and drawn once at the top and bottom of the result. Lazy loading is tolerated: a small share of changed
/// rows in the overlap does not break the match. Pixels live in memory only; <see cref="Clear"/> zeroes everything held.
/// </summary>
public sealed class FrameStitcher
{
    /// <summary>Share of the screen height a sample must add to be kept ("about one screen" of new content, lenient).</summary>
    public const double DefaultMinNewFraction = 0.5;

    /// <summary>The stitched buffer (header + body + footer) may hold at most this many selection heights.</summary>
    public const int DefaultCapScreens = 5;

    /// <summary>At least this share of the informative (non-uniform) overlap rows must match for a shift to be accepted.</summary>
    public const double MatchShare = 0.9;

    private sealed class Entry
    {
        public required Frame Frame { get; init; }
        public required ulong[] Hashes { get; init; }
        public required bool[] Uniform { get; init; }
        public int Offset { get; set; }          // document row of the sample's top row, relative to frame 1
        public int End => Offset + Frame.Height;
    }

    private readonly double _minNewFraction;
    private readonly int _capScreens;
    private readonly List<int> _keptOffsets = new();
    private Entry? _last;      // last kept sample, kept for matching only
    private Entry? _tail;
    private int _minOffset, _maxEnd;

    // The growing buffer: body rows (without header and footer) in document coordinates [_canvasTop, _canvasTop + _canvasRows).
    private byte[]? _canvas;
    private int _canvasTop, _canvasRows, _header, _footerRows, _stride, _height;
    private byte[]? _headerPixels, _footerPixels;

    public FrameStitcher(double minNewFraction = DefaultMinNewFraction, int capScreens = DefaultCapScreens)
    {
        _minNewFraction = minNewFraction;
        _capScreens = capScreens;
    }

    public int KeptCount => _keptOffsets.Count;
    public bool HasTail => _tail != null;

    /// <summary>Offset (document rows, relative to frame 1) of each kept sample, in the order they were kept. For tests and logs.</summary>
    public IReadOnlyList<int> KeptOffsets => _keptOffsets.ToArray();

    /// <summary>Bytes held by the stitched buffer (header, body and footer), for the memory-cap check and tests.</summary>
    public long BufferBytes => _canvas == null ? 0 : (long)(_canvasRows + _header + _footerRows) * _stride;

    /// <summary>Takes ownership of the frame. Samples that are not kept are cleared here; kept rows are copied into the buffer.</summary>
    public AddOutcome Add(Frame frame)
    {
        var entry = Hash(frame);
        if (_last == null)
        {
            _last = entry;
            _stride = frame.Width * 4;
            _height = frame.Height;
            _keptOffsets.Add(0);
            _minOffset = 0;
            _maxEnd = frame.Height;
            return AddOutcome.Kept;
        }

        if (frame.Width != _last.Frame.Width || frame.Height != _last.Frame.Height)
        {
            frame.Clear();
            return AddOutcome.SizeMismatch;
        }
        if (!TryFindShift(_last, entry, out var shift, out var header, out var footer))
        {
            frame.Clear();
            return AddOutcome.NoOverlap;
        }
        if (shift == 0)
        {
            frame.Clear();
            return AddOutcome.NoNewContent;
        }

        if (_canvas == null) InitBuffer(_last.Frame, header, footer); // first scroll: header and footer are known now

        entry.Offset = _last.Offset + shift;
        var added = NewRows(entry);
        if (added <= 0)
        {
            frame.Clear();
            return AddOutcome.NoNewContent;
        }
        if (added < _minNewFraction * (_height - _header - _footerRows))
        {
            ClearTail();
            _tail = entry;
            return AddOutcome.TooLittleNewContent;
        }
        if (!Append(entry))
        {
            frame.Clear();
            return AddOutcome.MemoryCap;
        }

        ClearTail();
        _last.Frame.Clear(); // the raw previous sample is no longer needed
        _last = entry;
        _keptOffsets.Add(entry.Offset);
        return AddOutcome.Kept;
    }

    /// <summary>Stitches everything into one BGRA image (appending the tail if it still adds content). Null when there are no frames.</summary>
    public Frame? Build() => BuildWithCounts()?.Image;

    /// <summary>Like <see cref="Build"/>, with the counts for the log. The stitcher should be cleared afterwards.</summary>
    public StitchResult? BuildWithCounts()
    {
        if (_last == null) return null;
        if (_canvas == null)
            return new StitchResult(new Frame(_last.Frame.Width, _last.Frame.Height, (byte[])_last.Frame.Pixels.Clone()), 1, 0);

        var tailUsed = 0;
        if (_tail != null && NewRows(_tail) > 0 && Append(_tail)) tailUsed = 1;

        var total = _header + _canvasRows + _footerRows;
        var pixels = new byte[checked(_stride * total)];
        if (_header > 0) Buffer.BlockCopy(_headerPixels!, 0, pixels, 0, _header * _stride);
        Buffer.BlockCopy(_canvas, 0, pixels, _header * _stride, _canvasRows * _stride);
        if (_footerRows > 0) Buffer.BlockCopy(_footerPixels!, 0, pixels, (_header + _canvasRows) * _stride, _footerRows * _stride);
        return new StitchResult(new Frame(_stride / 4, total, pixels), KeptCount, tailUsed);
    }

    /// <summary>Zeroes and drops everything held: the last sample, the tail and the buffer.</summary>
    public void Clear()
    {
        _last?.Frame.Clear();
        _last = null;
        ClearTail();
        if (_canvas != null) Array.Clear(_canvas);
        if (_headerPixels != null) Array.Clear(_headerPixels);
        if (_footerPixels != null) Array.Clear(_footerPixels);
        _canvas = _headerPixels = _footerPixels = null;
        _canvasRows = _canvasTop = _header = _footerRows = 0;
        _keptOffsets.Clear();
        _minOffset = _maxEnd = 0;
    }

    private void ClearTail()
    {
        _tail?.Frame.Clear();
        _tail = null;
    }

    private int CapRows => _capScreens * _height;

    /// <summary>Starts the buffer from frame 1: header and footer rows are stored apart, the body goes into the buffer.</summary>
    private void InitBuffer(Frame first, int header, int footer)
    {
        _header = header;
        _footerRows = footer;
        _headerPixels = new byte[header * _stride];
        _footerPixels = new byte[footer * _stride];
        Buffer.BlockCopy(first.Pixels, 0, _headerPixels, 0, header * _stride);
        Buffer.BlockCopy(first.Pixels, (_height - footer) * _stride, _footerPixels, 0, footer * _stride);

        var body = _height - header - footer;
        _canvas = new byte[checked(CapRows * _stride)]; // allocated once at its cap, so it never grows
        Buffer.BlockCopy(first.Pixels, header * _stride, _canvas, 0, body * _stride);
        _canvasTop = header;   // frame 1 sits at document offset 0
        _canvasRows = body;
    }

    /// <summary>Copies the body rows of a kept sample into the buffer (new rows extend it, overlapping rows are refreshed). False if over the cap.</summary>
    private bool Append(Entry e)
    {
        var a = e.Offset + _header;                       // first body row, document coordinates
        var b = e.Offset + _height - _footerRows;         // end of body rows
        var top = Math.Min(_canvasTop, a);
        var bottom = Math.Max(_canvasTop + _canvasRows, b);
        if (_header + (bottom - top) + _footerRows > CapRows) return false;

        if (top < _canvasTop) // grow upwards: move what we have down
        {
            var shiftRows = _canvasTop - top;
            Buffer.BlockCopy(_canvas!, 0, _canvas!, shiftRows * _stride, _canvasRows * _stride);
            _canvasTop = top;
        }
        var extendsBottom = b > _canvasTop + _canvasRows;
        Buffer.BlockCopy(e.Frame.Pixels, _header * _stride, _canvas!, (a - _canvasTop) * _stride, (b - a) * _stride);
        _canvasRows = bottom - _canvasTop;

        if (extendsBottom && _footerRows > 0)
            Buffer.BlockCopy(e.Frame.Pixels, (_height - _footerRows) * _stride, _footerPixels!, 0, _footerRows * _stride);
        _minOffset = Math.Min(_minOffset, e.Offset);
        _maxEnd = Math.Max(_maxEnd, e.End);
        return true;
    }

    /// <summary>Rows of the sample that lie outside the range already covered by kept samples.</summary>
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
