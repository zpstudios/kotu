using Xunit;

namespace KOTU.Module.Audio.Tests;

public class AudioQuickInfoTests
{
    [Fact]
    public void Warmup_batches_all_display_keys_once_and_keeps_optional_labels()
    {
        var queries = 0;
        var rows = AudioQuickInfo.BatchRows(keys =>
        {
            queries++;
            Assert.Contains("System.Title", keys);
            Assert.Contains("System.Media.Duration", keys);
            Assert.Contains("System.Audio.SampleRate", keys);
            return new() { ["System.Title"] = "Example", ["System.Media.Duration"] = TimeSpan.TicksPerSecond };
        });
        Assert.Equal(1, queries);
        Assert.True(rows[0].IsSeparator);
        Assert.Equal(AudioQuickInfo.BlankPropertyRows().Select(row => row.Label), rows.Skip(1).Select(row => row.Label));
        Assert.Contains(rows, row => row.Label == "Title" && row.Value == "Example");
        Assert.Contains(rows, row => row.Label == AudioQuickInfo.DurationLabel && row.Value.Length > 0);
    }
}
