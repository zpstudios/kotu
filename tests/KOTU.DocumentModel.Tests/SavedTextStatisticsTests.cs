using System.Text;
using Xunit;

namespace KOTU.DocumentModel.Tests;

public class SavedTextStatisticsTests
{
    [Theory]
    [InlineData("", 1)]
    [InlineData("one", 1)]
    [InlineData("a\r\nb\n\rc\r", 5)]
    [InlineData("\r\n", 2)]
    public void Logical_lines_include_empty_final_line(string text, int expected)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
        Assert.Equal(expected, SavedTextStatistics.Read(stream)?.Lines);
    }

    [Theory]
    [InlineData("UTF-8")]
    [InlineData("UTF-8 BOM")]
    [InlineData("UTF-16 LE")]
    [InlineData("UTF-16 BE")]
    [InlineData("CP949")]
    public void Shared_decoding_keeps_encoding_and_line_counts(string name)
    {
        var encoding = name switch
        {
            "UTF-8" => new UTF8Encoding(false), "UTF-8 BOM" => new UTF8Encoding(true),
            "UTF-16 LE" => Encoding.Unicode, "UTF-16 BE" => Encoding.BigEndianUnicode,
            _ => CodePagesEncodingProvider.Instance.GetEncoding(949)!,
        };
        const string text = "가나다\r\n둘\n";
        using var stream = new MemoryStream(encoding.GetPreamble().Concat(encoding.GetBytes(text)).ToArray());
        var stats = SavedTextStatistics.Read(stream);
        Assert.Equal(name, stats?.Encoding);
        Assert.Equal("CRLF", stats?.NewLine);
        Assert.Equal(3, stats?.Lines);
        Assert.Equal(text.Length, stats?.Characters);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void Details_size_limit_skips_oversized_without_reading_but_panel_retains_prefix_policy(int delta)
    {
        using var stream = new CountingStream(new byte[SavedTextStatistics.CountBytes + delta]);
        var result = SavedTextStatistics.Read(stream, skipOversized: true);
        if (delta > 0) { Assert.Null(result); Assert.Equal(0, stream.BytesRead); }
        else { Assert.Equal(1, result?.Lines); Assert.Equal(stream.Length, stream.BytesRead); }
        stream.Position = 0;
        var panel = SavedTextStatistics.Read(stream);
        Assert.Equal("UTF-8", panel?.Encoding);
        Assert.Equal(delta > 0 ? null : (int?)1, panel?.Lines);
    }

    [Fact]
    public void Small_text_warmup_checks_handle_length_without_losing_regular_selection_rows()
    {
        const int budget = 512 * 1024;
        using var stream = new CountingStream(new byte[budget + 1]);
        Assert.Null(SavedTextStatistics.Read(stream, maxBytes: budget));
        Assert.Equal(0, stream.BytesRead);
        Assert.Equal(1, SavedTextStatistics.Read(stream)?.Lines);
        using var small = new CountingStream(new byte[300_000]);
        var warmed = SavedTextStatistics.Read(small, maxBytes: budget);
        small.Position = 0;
        Assert.Equal(SavedTextStatistics.Read(small), warmed);
    }

    [Fact]
    public void Cancellation_during_read_does_not_finish_or_count_remaining_bytes()
    {
        using var cancellation = new CancellationTokenSource();
        using var stream = new CountingStream(new byte[512 * 1024], cancellation.Cancel);
        Assert.Throws<OperationCanceledException>(() => SavedTextStatistics.Read(stream, true, cancellation.Token));
        Assert.Equal(64 * 1024, stream.BytesRead);
    }

    [Fact]
    public void Truncated_stream_is_a_read_failure_not_an_invented_line_count()
    {
        using var stream = new CountingStream(new byte[4], () => { }) { FailRead = true };
        Assert.Throws<IOException>(() => SavedTextStatistics.Read(stream));
    }

    [Fact]
    public void Legacy_64KiB_probe_keeps_its_own_prefix_and_trims_partial_utf8_tail()
    {
        var bytes = Enumerable.Repeat((byte)'a', 64 * 1024).ToArray();
        bytes[^1] = 0xEA;
        Assert.Equal("UTF-8", SavedTextStatistics.DetectKind(bytes, truncated: true));
        Assert.Equal("CP949", SavedTextStatistics.DetectKind(bytes, truncated: false));
    }

    private sealed class CountingStream(byte[] bytes, Action? afterRead = null) : MemoryStream(bytes)
    {
        internal long BytesRead;
        internal bool FailRead;
        public override int Read(byte[] buffer, int offset, int count)
        {
            if (FailRead) throw new IOException("fixture");
            var read = base.Read(buffer, offset, count);
            BytesRead += read;
            afterRead?.Invoke();
            return read;
        }
    }
}
