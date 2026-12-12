using KOTU.Core.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KOTU.App.Controls;

public sealed partial class ThumbnailExplorer
{
    private CancellationTokenSource? _largestItemsCancellation;

    private void CancelLargestItems() => _largestItemsCancellation?.Cancel();

    private async Task ShowLargestItemsAsync(MenuIntent intent)
    {
        if (ColumnSession is not { } session || XamlRoot is not { } root || !intent.Vm.IsFolder ||
            App.Services.GetRequiredService<WindowManager>().FindWindowForRoot(root) is not { } owner) return;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(intent.Vm.Requests.Token);
        var token = cancellation.Token;
        var stamp = (session.Generation, session.MetadataGeneration, session.FolderSizes.Revision);
        var gate = ExplorerDialogs.GateFor(root);
        ContentDialog? dialog = null;
        var visible = false;
        var acquired = false;
        Task? loading = null;
        var reload = false;
        Action<Func<string, bool>>? refresh = null;
        _largestItemsCancellation = cancellation;

        bool Current() => !token.IsCancellationRequested && ReferenceEquals(session, ColumnSession) &&
            ReferenceEquals(XamlRoot, root) && MenuStillCurrent(intent, MenuCommand.Largest) &&
            stamp == (session.Generation, session.MetadataGeneration, session.FolderSizes.Revision);

        void HideIfVisible()
        {
            if (visible)
            {
                try { dialog?.Hide(); }
                catch { /* 창이 이미 사라졌으면 ShowAsync의 종료 경로가 정리한다. */ }
            }
        }
        // VM 해제·Unloaded·탐색 무효화의 호출 스택에서는 대화상자 레이아웃을 바꾸지 않는다.
        using var cancellationRegistration = token.Register(() => DispatcherQueue.TryEnqueue(HideIfVisible));
        void Cancel() => cancellation.Cancel();
        void OnUnloaded(object sender, RoutedEventArgs args) => Cancel();
        void OnOwnerClosed(object sender, WindowEventArgs args)
        {
            Cancel();
            // 최상위 창이 닫히면 디스패처가 더 돌지 않을 수 있다. 기존 UpdateFlow의 Closed 계약.
            HideIfVisible();
        }
        Unloaded += OnUnloaded;
        owner.Closed += OnOwnerClosed;
        session.FolderSizes.Changed += Cancel;
        try
        {
            await gate.WaitAsync(token);
            acquired = true;
            if (!Current()) return;

            var status = new TextBlock { Text = "Calculating…", TextWrapping = TextWrapping.Wrap };
            var progress = new ProgressRing { IsActive = true, Width = 24, Height = 24,
                HorizontalAlignment = HorizontalAlignment.Left };
            var rows = new StackPanel { Spacing = 10 };
            var details = new TextBlock { FontSize = 12, Opacity = 0.7, TextWrapping = TextWrapping.Wrap };
            var body = new StackPanel { Spacing = 12, MaxWidth = 460 };
            var path = new TextBlock { Text = intent.Vm.Path, TextTrimming = TextTrimming.CharacterEllipsis,
                FontSize = 12, Opacity = 0.7 };
            ToolTipService.SetToolTip(path, intent.Vm.Path);
            body.Children.Add(path);
            body.Children.Add(status);
            body.Children.Add(progress);
            body.Children.Add(rows);
            body.Children.Add(details);
            body.Children.Add(new TextBlock { Text = ExplorerFolderSizeText.Scope, FontSize = 12,
                Opacity = 0.7, TextWrapping = TextWrapping.Wrap });
            dialog = new ContentDialog
            {
                XamlRoot = root, Title = "Largest items", CloseButtonText = "Close",
                DefaultButton = ContentDialogButton.Close,
                Content = new ScrollViewer { Content = body, MaxHeight = Math.Max(120, Math.Min(360, root.Size.Height - 210)),
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
            };
            dialog.Closing += (_, _) => cancellation.Cancel();
            visible = true;
            var showing = dialog.ShowAsync();
            refresh = affected =>
            {
                if (!visible || !Current() || !affected(intent.Vm.Path)) return;
                if (loading is { IsCompleted: false }) reload = true;
                else loading = LoadLargestItemsAsync();
            };
            session.FolderSizes.SubtreesChanged += refresh;
            loading = LoadLargestItemsAsync();
            await showing;

            async Task LoadLargestItemsAsync()
            {
                do
                {
                    reload = false;
                    await ReadLargestItemsAsync();
                } while (reload && Current() && visible);
            }

            async Task ReadLargestItemsAsync()
            {
                try
                {
                    var result = await session.FolderSizes.GetLargestAsync(intent.Vm.Path, cancellation: token);
                    if (!Current() || !visible) return;
                    rows.Children.Clear();
                    progress.IsActive = false;
                    progress.Visibility = Visibility.Collapsed;
                    status.Text = result.Total.Status switch
                    {
                        ExplorerSizeStatus.Unavailable => "The folder size is unavailable.",
                        ExplorerSizeStatus.Partial => "Incomplete results — some items could not be counted. Order may change when all items are available.",
                        _ when result.Items.Count == 0 => "This folder is empty.",
                        _ => $"Largest {result.Items.Count} {(result.Items.Count == 1 ? "item" : "items")} · Total {ExplorerFolderSizeText.Size(result.Total)}",
                    };
                    if (result.Total.Status == ExplorerSizeStatus.Partial)
                        status.Text += $"\nCounted size: {ExplorerFolderSizeText.Size(result.Total)}";
                    for (var index = 0; index < result.Items.Count; index++)
                        rows.Children.Add(LargestItemRow(result.Items[index], index + 1));
                    details.Text = string.Join("\n", new[] { ExplorerFolderSizeText.Snapshot(result.Total),
                        ExplorerFolderSizeText.Issues(result.Total.Issues) }.Where(text => text.Length > 0));
                }
                catch (OperationCanceledException) { }
                catch
                {
                    if (!Current() || !visible) return;
                    rows.Children.Clear();
                    details.Text = string.Empty;
                    progress.IsActive = false;
                    progress.Visibility = Visibility.Collapsed;
                    status.Text = "The folder size is unavailable. Close this window and try Refresh.";
                }
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            visible = false;
            if (refresh is not null) session.FolderSizes.SubtreesChanged -= refresh;
            cancellation.Cancel();
            // GetAsync의 소비자 대기는 취소로 즉시 끝난다. 워커나 파일시스템 호출은 기다리지 않는다.
            try { if (loading is not null) await loading; }
            finally
            {
                session.FolderSizes.Changed -= Cancel;
                owner.Closed -= OnOwnerClosed;
                Unloaded -= OnUnloaded;
                if (ReferenceEquals(_largestItemsCancellation, cancellation)) _largestItemsCancellation = null;
                if (acquired) gate.Release();
            }
        }
    }

    private static Grid LargestItemRow(ExplorerSizedItem item, int rank)
    {
        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var label = new StackPanel { Spacing = 2 };
        label.Children.Add(new TextBlock { Text = $"{rank}. {item.Name}", TextTrimming = TextTrimming.CharacterEllipsis });
        label.Children.Add(new TextBlock { Text = item.IsFolder ? "Folder" : "File", FontSize = 12, Opacity = 0.65 });
        ToolTipService.SetToolTip(label, item.Path);
        row.Children.Add(label);
        var size = new TextBlock { Text = ExplorerFolderSizeText.Size(item.Size), VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Right, FontSize = 12 };
        ToolTipService.SetToolTip(size, ExplorerFolderSizeText.Tooltip(item.Size));
        Grid.SetColumn(size, 1);
        row.Children.Add(size);
        return row;
    }
}
