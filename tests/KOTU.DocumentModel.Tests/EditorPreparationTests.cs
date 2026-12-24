using Xunit;

namespace KOTU.DocumentModel.Tests;

public sealed class EditorPreparationTests
{
    [Fact]
    public void LoadingExcerptDoesNotSplitSurrogatesOrCrLf()
    {
        var prefix = new string('a', 2047);
        Assert.Equal(prefix + "…", InitialEditorText.StartupExcerpt(prefix + "😀tail"));
        Assert.Equal(prefix + "…", InitialEditorText.StartupExcerpt(prefix + "\r\ntail"));
        Assert.Same(prefix, InitialEditorText.StartupExcerpt(prefix));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SuccessfulInitializationRequiresBothSteps(bool filesFirst)
    {
        var files = new TaskCompletionSource<string?>();
        var browser = new TaskCompletionSource();
        var startup = InitialEditorText.WaitForStartupAsync(files.Task, browser.Task, default);
        if (filesFirst) files.SetResult("assets"); else browser.SetResult();
        Assert.False(startup.IsCompleted);
        if (filesFirst) browser.SetResult(); else files.SetResult("assets");
        Assert.Equal("assets", await startup);
    }

    [Fact]
    public async Task MissingAssetsDoNotWaitForBrowser()
    {
        var browser = new TaskCompletionSource();
        var startup = InitialEditorText.WaitForStartupAsync(Task.FromResult<string?>(null), browser.Task, default);
        await Assert.ThrowsAsync<FileNotFoundException>(() => startup.WaitAsync(TimeSpan.FromSeconds(1)));
        browser.SetException(new InvalidOperationException());
    }

    [Fact]
    public async Task BrowserFailureDoesNotWaitForAssetScan()
    {
        var files = new TaskCompletionSource<string?>();
        var startup = InitialEditorText.WaitForStartupAsync(files.Task, Task.FromException(new IOException()), default);
        await Assert.ThrowsAsync<IOException>(() => startup.WaitAsync(TimeSpan.FromSeconds(1)));
        files.SetResult(null);
    }

    [Fact]
    public async Task ClosingDuringStartupCancelsBothPendingWaits()
    {
        using var lifetime = new CancellationTokenSource();
        var files = new TaskCompletionSource<string?>();
        var browser = new TaskCompletionSource();
        var startup = InitialEditorText.WaitForStartupAsync(files.Task, browser.Task, lifetime.Token);
        lifetime.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => startup.WaitAsync(TimeSpan.FromSeconds(1)));
        files.SetResult("assets");
        browser.SetResult();
    }
}
