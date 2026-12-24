using KOTU.Core.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KOTU.App.Controls;

public sealed partial class ThumbnailExplorer
{
    private async Task ShowFileSearchAsync(MenuIntent intent)
    {
        if (ColumnSession is not { } session || XamlRoot is not { } root ||
            App.Services.GetRequiredService<WindowManager>().FindWindowForRoot(root) is not { } owner) return;
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(intent.Vm.Requests.Token);
        var token = lifetime.Token;
        var gate = ExplorerDialogs.GateFor(root);
        var acquired = false;
        var visible = false;
        var live = false;
        CancellationTokenSource? request = null;
        ContentDialog? dialog = null;
        ExplorerListing.Entry? target = null;
        ContentDialogResult action = ContentDialogResult.None;
        bool Current() => !token.IsCancellationRequested && ReferenceEquals(ColumnSession, session) &&
            ReferenceEquals(XamlRoot, root) && intent.Target.Generation == _menuGeneration &&
            intent.ShowSequence == _showSeq && IsLoaded && IsVisibleSurface();

        void Hide()
        {
            if (!visible) return;
            try { dialog?.Hide(); }
            catch { /* The owner may already have closed. */ }
        }
        void OnUnloaded(object sender, RoutedEventArgs args) => lifetime.Cancel();
        void OnClosed(object sender, WindowEventArgs args) { lifetime.Cancel(); Hide(); }
        void OnViewChanged(string folder, IReadOnlyList<ExplorerListing.Entry> entries) => lifetime.Cancel();
        void OnNavigation(string folder) => lifetime.Cancel();
        using var registration = token.Register(() => DispatcherQueue.TryEnqueue(Hide));
        Unloaded += OnUnloaded;
        owner.Closed += OnClosed;
        session.ViewChanged += OnViewChanged;
        session.NavigationStarted += OnNavigation;
        try
        {
            await gate.WaitAsync(token);
            acquired = true;
            if (!Current()) return;

            var body = new StackPanel { Spacing = 8, MaxWidth = 460 };
            var folder = new TextBlock { Text = intent.Vm.Path, FontSize = 12, Opacity = 0.8,
                TextTrimming = TextTrimming.CharacterEllipsis };
            ToolTipService.SetToolTip(folder, folder.Text);
            body.Children.Add(folder);
            var name = new TextBox { Header = "Name contains", PlaceholderText = "Any name" };
            var extensions = new TextBox { Header = "Extensions", PlaceholderText = "e.g. txt, md" };
            var min = new TextBox { Header = "Min bytes", PlaceholderText = "0" };
            var max = new TextBox { Header = "Max bytes", PlaceholderText = "No limit" };
            var from = new TextBox { Header = "Modified from", PlaceholderText = "yyyy-MM-dd" };
            var to = new TextBox { Header = "Modified to", PlaceholderText = "yyyy-MM-dd" };
            Pair(name, extensions);
            Pair(min, max);
            Pair(from, to);
            var search = new Button { Content = "Search" };
            var stop = new Button { Content = "Stop", IsEnabled = false };
            var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            controls.Children.Add(search);
            controls.Children.Add(stop);
            body.Children.Add(controls);
            const string hint = "Search local files in this folder and its subfolders. All fields are optional.";
            var status = new TextBlock { Text = hint, TextWrapping = TextWrapping.Wrap, FontSize = 12 };
            body.Children.Add(status);
            var files = new List<ExplorerListing.Entry>();
            var list = new ListView { Height = Math.Clamp(root.Size.Height - 530, 108, 240),
                SelectionMode = ListViewSelectionMode.Single };
            body.Children.Add(list);
            var detail = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, IsTextSelectionEnabled = true };
            body.Children.Add(detail);
            dialog = new ContentDialog
            {
                XamlRoot = root, Title = "Search subfolders", Content = body,
                PrimaryButtonText = "Open file", SecondaryButtonText = "Go to folder", CloseButtonText = "Close",
                IsPrimaryButtonEnabled = false, IsSecondaryButtonEnabled = false,
            };
            list.SelectionChanged += (_, _) =>
            {
                var index = list.SelectedIndex;
                target = index >= 0 && index < files.Count ? files[index] : null;
                dialog.IsPrimaryButtonEnabled = dialog.IsSecondaryButtonEnabled = target is not null;
                detail.Text = target is null ? "" : $"{target.Path}\n{target.Size:N0} bytes · Modified {target.Modified:yyyy-MM-dd HH:mm:ss}";
            };
            search.Click += async (_, _) => { live = true; await RefreshAsync(false); };
            stop.Click += (_, _) =>
            {
                live = false;
                CancelRequest();
                status.Text = $"Stopped · {files.Count:N0} found. Press Search to restart.";
            };
            foreach (var field in new[] { name, extensions, min, max, from, to })
                field.TextChanged += async (_, _) => await RefreshAsync(true);
            dialog.Closing += (_, _) => { visible = false; CancelRequest(); };
            visible = true;
            action = await dialog.ShowAsync();

            void Pair(TextBox left, TextBox right)
            {
                var row = new Grid { ColumnSpacing = 10 };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.Children.Add(left);
                Grid.SetColumn(right, 1);
                row.Children.Add(right);
                body.Children.Add(row);
            }

            void CancelRequest()
            {
                request?.Cancel();
                request = null;
                stop.IsEnabled = false;
            }

            async Task RefreshAsync(bool debounce)
            {
                if (!visible || !Current()) return;
                CancelRequest();
                list.SelectedIndex = -1;
                list.Items.Clear();
                files.Clear();
                if (!live) { status.Text = hint; return; }
                using var run = CancellationTokenSource.CreateLinkedTokenSource(token);
                request = run;
                bool Latest() => ReferenceEquals(request, run) && !run.IsCancellationRequested && visible && Current();
                stop.IsEnabled = true;
                status.Text = "Searching…";
                try
                {
                    if (debounce) await Task.Delay(300, run.Token);
                    if (!Latest()) return;
                    var query = new ExplorerFileSearch(name.Text, extensions.Text, min.Text, max.Text, from.Text, to.Text);
                    var counts = "";
                    await foreach (var batch in query.FindAsync(intent.Target.Clicked, session.ShowHidden, run.Token))
                    {
                        if (!Latest()) return;
                        foreach (var file in batch.Files)
                        {
                            files.Add(file);
                            list.Items.Add($"{file.Name} · {ExplorerListing.FormatSize(file.Size)} · {file.Modified:yyyy-MM-dd}\n{Path.GetRelativePath(intent.Vm.Path, file.Path)}");
                        }
                        counts = $"{files.Count:N0} found · {batch.Checked:N0} files checked · {batch.Skipped:N0} skipped";
                        if (batch.Limited) counts += " · Limit reached. Narrow the search.";
                        status.Text = $"Searching… {counts}";
                        await Task.Yield();
                    }
                    if (Latest()) status.Text = counts;
                }
                catch (OperationCanceledException) { }
                catch (FormatException ex) { if (Latest()) status.Text = ex.Message; }
                catch { if (Latest()) status.Text = "Search failed. Check that the folder is still available."; }
                finally
                {
                    if (ReferenceEquals(request, run)) CancelRequest();
                }
            }
        }
        catch (OperationCanceledException) { return; }
        finally
        {
            visible = false;
            request?.Cancel();
            session.ViewChanged -= OnViewChanged;
            session.NavigationStarted -= OnNavigation;
            owner.Closed -= OnClosed;
            Unloaded -= OnUnloaded;
            if (acquired) gate.Release();
        }
        if (action == ContentDialogResult.None || target is not { } selected || !Current()) return;
        var valid = await ExplorerFileSearch.CanUseAsync(selected);
        if (!Current() || !MenuStillCurrent(intent, MenuCommand.Search)) return;
        if (!valid) { ShowNotice("The result changed or is unavailable. Search again."); return; }
        if (action == ContentDialogResult.Primary) FileActivated?.Invoke(selected.Path);
        else if (Path.GetDirectoryName(selected.Path) is { } parent) FolderActivated?.Invoke(parent);
    }
}
