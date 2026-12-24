using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using FileOrganizerPro.Controls;
using FileOrganizerPro.Models;
using FileOrganizerPro.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.UI;

namespace FileOrganizerPro.Views;

public sealed partial class HomePage : Page, ILocalizedPage
{
    private const int MaxLogLines = 400;
    private const int LogTrimSlack = 64;

    private static readonly SolidColorBrush InfoBrush = new(Color.FromArgb(0xFF, 0x60, 0xA6, 0xFA));
    private static readonly SolidColorBrush SuccessBrush = new(Color.FromArgb(0xFF, 0x10, 0xB9, 0x81));
    private static readonly SolidColorBrush WarningBrush = new(Color.FromArgb(0xFF, 0xF5, 0x9E, 0x0B));
    private static readonly SolidColorBrush ErrorBrush = new(Color.FromArgb(0xFF, 0xEF, 0x44, 0x44));

    private readonly AppSettingsStore _settings = App.Settings;
    private readonly OrganizerEngine _engine = new();
    private readonly ObservableCollection<LogLine> _log = new();
    private readonly HashSet<string> _categories = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<MoveRecord> _moves = new();
    private readonly List<string> _createdDirs = new();
    private readonly List<PreviewEntry> _previewEntries = new();
    private string? _runRoot;

    private CancellationTokenSource? _cts;
    private Stopwatch _clock = new();
    private bool _isRunning;
    private bool _dryRun;
    private bool _suppress;
    private bool _scrollPending;

    public HomePage()
    {
        InitializeComponent();

        LogList.ItemsSource = _log;
        DuplicateToggle.IsOn = _settings.DetectDuplicates;
        FlattenToggle.IsOn = _settings.FlattenToRoot;
        DryRunToggle.IsOn = _settings.DryRun;
        _dryRun = _settings.DryRun;
        ApplyTileStates();

        _engine.FilesFound += OnFilesFound;
        _engine.ProgressChanged += OnProgressChanged;
        _engine.DuplicatesFound += OnDuplicatesFound;
        _engine.Status += OnEngineStatus;
        _engine.DryRunFile += OnDryRunFile;
        _engine.FileMoved += OnFileMoved;
        _engine.CategoryTouched += OnCategoryTouched;
        _engine.FolderRecycled += OnFolderRecycled;

        BuildRecentChips();
        Loaded += (_, _) => ApplyTexts();
    }

    private string Tr(string key) => Loc.Get(key, _settings.Language);

    private string Trf(string key, params (string, object)[] values) =>
        Loc.Format(key, _settings.Language, values);

    // ------------------------------------------------------------ localisation

    public void ApplyTexts()
    {
        FlowDirection = _settings.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        HeroTitle.Text = Tr("hero_title");
        HeroDesc.Text = Tr("home_sub");
        StartText.Text = Tr("start_btn");
        ConfigureButton.Content = Tr("view_config");

        StatFiles.Label = Tr("stats_files");
        StatCategories.Label = Tr("stats_categories");
        StatDuplicates.Label = Tr("stats_duplicates");
        StatTime.Label = Tr("stats_time");

        DropTitle.Text = Tr("drop_zone_title");
        DropDesc.Text = Tr("drop_zone_desc");

        TargetTitle.Text = Tr("target_dir");
        BrowseText.Text = Tr("browse");
        RecentTitle.Text = Tr("recent");
        PathBox.PlaceholderText = Tr("select_folder");

        OptionsTitle.Text = Tr("options");
        OptionsHint.Text = Tr("rules_saved");
        ScopeNote.Text = Tr("scope_note");
        DuplicateTile.Title = Tr("detect_duplicates");
        DuplicateTile.Description = Tr("detect_duplicates_desc");
        PreviewTile.Title = Tr("dry_run");
        PreviewTile.Description = Tr("dry_run_desc");
        FlattenTile.Title = Tr("flatten_to_root");
        FlattenTile.Description = Tr("flatten_to_root_desc");

        ProgressTitle.Text = Tr("task_progress");
        StopText.Text = Tr("stop");
        UndoText.Text = Tr("undo");
        UndoHint.Text = Tr("undo_hint");

        if (!_isRunning && string.IsNullOrEmpty(StatusLine.Text))
            StatusLine.Text = Tr("log_empty");

        RefreshBadge();
    }

    private void RefreshBadge()
    {
        TargetBadge.Text = _dryRun ? Tr("preview_badge") : Tr("engine_active");
    }

    // ----------------------------------------------------------- target path

    public void SetTargetPath(string path)
    {
        _suppress = true;
        PathBox.Text = path;
        _suppress = false;
        Fx.Fade(DropFill, 0.85);
        Fx.Fade(DropFill, 0.0, 620);
        DropTitle.Text = Path.GetFileName(path.TrimEnd('\\', '/')) is { Length: > 0 } name
            ? name
            : path;
    }

    private void OnPathChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppress) return;
        DropTitle.Text = Tr("drop_zone_title");
    }

    private void OnConfigureClicked(object sender, RoutedEventArgs e)
    {
        var relative = TargetCard.TransformToVisual(Scroller).TransformPoint(new Windows.Foundation.Point(0, 0));
        Scroller.ChangeView(null, Math.Max(0, Scroller.VerticalOffset + relative.Y - 12), null);
        PathBox.Focus(FocusState.Programmatic);
        PathBox.SelectAll();
    }

    private void OnBrowseClicked(object sender, RoutedEventArgs e) => PickFolder();

    private void PickFolder()
    {
        var window = MainWindow.Current;
        if (window is null) return;

        var folder = FolderBrowser.Pick(window.Hwnd, PathBox.Text);
        if (folder is not null) SetTargetPath(folder);
    }

    // ------------------------------------------------------------ drop zone

    private void OnDropPointerEntered(object sender, PointerRoutedEventArgs e) => Fx.Fade(DropFill, 0.45);

    private void OnDropPointerExited(object sender, PointerRoutedEventArgs e) => Fx.Fade(DropFill, 0.0);

    private void OnDropTapped(object sender, TappedRoutedEventArgs e) => PickFolder();

    private void OnFolderDragEnter(object sender, DragEventArgs e)
    {
        Fx.Fade(DropFill, 0.6);
        UpdateDragState(e);
    }

    private void OnFolderDragOver(object sender, DragEventArgs e) => UpdateDragState(e);

    private void OnFolderDragLeave(object sender, DragEventArgs e) => Fx.Fade(DropFill, 0.0);

    private static void UpdateDragState(DragEventArgs e)
    {
        var accepted = e.DataView.Contains(StandardDataFormats.StorageItems);
        e.AcceptedOperation = accepted ? DataPackageOperation.Move : DataPackageOperation.None;
        e.DragUIOverride.IsCaptionVisible = true;
        e.DragUIOverride.IsGlyphVisible = true;
    }

    private async void OnFolderDrop(object sender, DragEventArgs e)
    {
        Fx.Fade(DropFill, 0.0);
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            Warn(Tr("unsupported_drop"));
            return;
        }

        try
        {
            var items = await e.DataView.GetStorageItemsAsync();
            var folder = items.FirstOrDefault(i => i.IsOfType(StorageItemTypes.Folder));
            if (folder is null)
            {
                Warn(Tr("unsupported_drop"));
                return;
            }
            e.AcceptedOperation = DataPackageOperation.Move;
            SetTargetPath(folder.Path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Warn(Tr("unsupported_drop"));
        }
    }

    private void Warn(string message)
    {
        MainWindow.Current?.ShowToast(Tr("error"), message, ToastKind.Warning);
        AppendLog(message, LogLevel.Warning);
    }

    // -------------------------------------------------------------- options

    private void OnFlattenToggled(object sender, RoutedEventArgs e)
    {
        _settings.FlattenToRoot = FlattenToggle.IsOn;
        _settings.Save();
        ApplyTileStates();
    }

    private void OnDuplicateToggled(object sender, RoutedEventArgs e)
    {
        _settings.DetectDuplicates = DuplicateToggle.IsOn;
        _settings.Save();
        ApplyTileStates();
    }

    private void OnDryRunToggled(object sender, RoutedEventArgs e)
    {
        _dryRun = DryRunToggle.IsOn;
        _settings.DryRun = DryRunToggle.IsOn;
        RefreshBadge();
        ApplyTileStates();
    }

    /// <summary>An engaged option keeps its accent wash so the three switches can be read
    /// at a glance instead of one by one.</summary>
    private void ApplyTileStates()
    {
        PreviewTile.IsActive = DryRunToggle.IsOn;
        DuplicateTile.IsActive = DuplicateToggle.IsOn;
        FlattenTile.IsActive = FlattenToggle.IsOn;
    }

    // ------------------------------------------------------------- run/stop

    private async void OnStartClicked(object sender, RoutedEventArgs e)
    {
        if (_isRunning)
        {
            Stop();
            return;
        }

        var path = PathBox.Text.Trim();
        if (string.IsNullOrEmpty(path) || !Directory.Exists(path))
        {
            Warn(Tr("path_error"));
            MainWindow.Current?.ShowToast(Tr("error"), Tr("path_error"), ToastKind.Warning);
            return;
        }

        _settings.AddRecentFolder(path);
        BuildRecentChips();
        await RunAsync(path, _dryRun);
    }

    /// <summary>Entry point used by the preview page once the plan is approved.</summary>
    public void RunForReal(string path) => _ = RunAsync(path, dryRun: false);

    private async Task RunAsync(string path, bool dryRun)
    {
        if (_isRunning) return;

        _runRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

        _isRunning = true;
        StartText.Text = Tr("stop");
        StartGlyph.Glyph = "\uE71A";
        StopButton.IsEnabled = true;
        UndoButton.IsEnabled = false;
        DuplicateToggle.IsEnabled = DryRunToggle.IsEnabled = FlattenToggle.IsEnabled = false;

        _log.Clear();
        _categories.Clear();
        _moves.Clear();
        _createdDirs.Clear();
        _previewEntries.Clear();
        StatCategories.Value = "0";
        StatDuplicates.Value = "0";
        StatTime.Value = "0.0s";
        SummaryPanel.Children.Clear();
        ProgressCard.Visibility = Visibility.Visible;
        Progress.IsIndeterminate = true;
        Progress.Value = 0;
        PercentText.Text = "0%";
        StatusLine.Text = dryRun ? Tr("starting_preview") : Tr("starting_org");
        MainWindow.Current?.SetEngineIndeterminate(true);
        _clock = Stopwatch.StartNew();

        var request = new OrganizeRequest
        {
            SourcePath = path,
            Formats = _settings.Formats.ToDictionary(k => k.Key, v => v.Value.ToList()),
            DryRun = dryRun,
            DetectDuplicates = _settings.DetectDuplicates && !dryRun,
            Language = _settings.Language,
            FlattenToRoot = _settings.FlattenToRoot,
        };

        _cts = new CancellationTokenSource();
        OrganizeResult result;
        try
        {
            result = await _engine.RunAsync(request, _cts.Token);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            AppendLog(ex.Message, LogLevel.Error);
            result = new OrganizeResult();
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
        }

        _clock.Stop();
        _isRunning = false;
        StartText.Text = Tr("start_btn");
        StartGlyph.Glyph = "\uE768";
        StopButton.IsEnabled = false;
        DuplicateToggle.IsEnabled = DryRunToggle.IsEnabled = FlattenToggle.IsEnabled = true;
        Progress.IsIndeterminate = false;
        Progress.Value = 100;
        PercentText.Text = "100%";
        MainWindow.Current?.SetEngineBusy(false, 100, Tr("engine_active"));

        StatFiles.Value = result.TotalFiles.ToString();
        StatCategories.Value = result.ByCategory.Count.ToString();
        StatDuplicates.Value = result.Duplicates.ToString();
        StatTime.Value = $"{result.Elapsed.TotalSeconds:0.0}s";
        ShowSummary(result);

        if (_moves.Count > 0) UndoButton.IsEnabled = true;

        if (dryRun)
        {
            if (!result.Cancelled) OpenPreview(path, request);
            return;
        }

        MainWindow.Current?.ShowToast(
            Tr("done"),
            Trf("notification_done", ("count", result.Processed)),
            result.Cancelled ? ToastKind.Warning : ToastKind.Success);
    }

    /// <summary>Hands the dry-run outcome to the graphical preview page.</summary>
    private void OpenPreview(string path, OrganizeRequest request)
    {
        if (_previewEntries.Count == 0)
        {
            AppendLog(Tr("preview_nothing"), LogLevel.Warning);
            MainWindow.Current?.ShowToast(Tr("preview_title"), Tr("preview_nothing"), ToastKind.Info);
            return;
        }

        MainWindow.Current?.ShowPreview(PreviewPlan.Build(path, request, _previewEntries));
    }

    private void OnStopClicked(object sender, RoutedEventArgs e) => Stop();

    private void Stop()
    {
        if (_cts is null) return;
        _cts.Cancel();
        StatusLine.Text = Tr("stopping");
        AppendLog(Tr("stopping"), LogLevel.Warning);
    }

    private void ShowSummary(OrganizeResult result)
    {
        SummaryPanel.Children.Clear();
        if (result.ByCategory.Count == 0) return;

        var chipStyle = (Style)Application.Current.Resources["ChipStyle"];
        foreach (var (category, count) in result.ByCategory.OrderByDescending(k => k.Value))
        {
            var chip = new Border
            {
                Style = chipStyle,
                Child = new TextBlock
                {
                    Text = $"{category}  ·  {count}",
                    FontSize = 12,
                    Foreground = (Brush)Application.Current.Resources["TextSecondary"],
                },
            };
            SummaryPanel.Children.Add(chip);
        }
    }

    // ------------------------------------------------------------ undo

    private async void OnUndoClicked(object sender, RoutedEventArgs e)
    {
        if (_moves.Count == 0) return;

        var dialog = new ContentDialog
        {
            Title = Tr("undo_title"),
            Content = Trf("undo_confirm", ("count", _moves.Count)),
            PrimaryButtonText = Tr("yes"),
            SecondaryButtonText = Tr("no"),
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
            RequestedTheme = ThemeService.IsDark ? ElementTheme.Dark : ElementTheme.Light,
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        PerformUndo();
    }

    private void PerformUndo()
    {
        var total = _moves.Count;
        var undone = 0;

        foreach (var move in _moves.AsEnumerable().Reverse())
        {
            try
            {
                if (!File.Exists(move.Destination)) continue;
                var target = move.Source;
                if (File.Exists(target))
                    target = Path.Combine(
                        Path.GetDirectoryName(target)!,
                        $"{Path.GetFileNameWithoutExtension(target)}_restored{Path.GetExtension(target)}");

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Move(move.Destination, target);
                undone++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppendLog($"{Path.GetFileName(move.Destination)}: {ex.Message}", LogLevel.Error);
            }
        }

        // Deepest first, so a parent is only tested once every child folder is gone.
        var candidates = _createdDirs
            .SelectMany(dir => AboveInsideRoot(dir, _runRoot))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(PathDepth);

        foreach (var dir in candidates)
        {
            try
            {
                if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                    Directory.Delete(dir);
            }
            catch (IOException)
            {
                // Directory still in use — leave it in place.
            }
        }

        _moves.Clear();
        _createdDirs.Clear();
        UndoButton.IsEnabled = false;
        StatDuplicates.Value = "0";
        StatCategories.Value = "0";

        AppendLog(Trf("undo_complete", ("undone", undone), ("total", total)), LogLevel.Success);
        MainWindow.Current?.ShowToast(Tr("undo_title"),
            Trf("undo_complete", ("undone", undone), ("total", total)), ToastKind.Info);
    }

    /// <summary>A folder plus each of its parents, stopping before the run root so the
    /// source folder itself is never a cleanup candidate.</summary>
    private static IEnumerable<string> AboveInsideRoot(string path, string? root)
    {
        if (string.IsNullOrEmpty(root)) yield break;
        var current = path;
        while (!string.IsNullOrEmpty(current)
               && current.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            yield return current;
            current = Path.GetDirectoryName(current);
        }
    }

    private static int PathDepth(string path) =>
        path.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries).Length;

    // ----------------------------------------------------- recent locations

    private void BuildRecentChips()
    {
        RecentPanel.Children.Clear();
        RecentSection.Visibility = _settings.RecentFolders.Count == 0
            ? Visibility.Collapsed
            : Visibility.Visible;

        var pill = (Style)Application.Current.Resources["PillButtonStyle"];
        foreach (var folder in _settings.RecentFolders.Take(8))
        {
            var display = Path.GetFileName(folder.TrimEnd('\\', '/'));
            var chip = new Button
            {
                Style = pill,
                Content = string.IsNullOrEmpty(display) ? folder : display,
                FontSize = 12,
            };
            ToolTipService.SetToolTip(chip, folder);
            var captured = folder;
            chip.Click += (_, _) => SetTargetPath(captured);
            RecentPanel.Children.Add(chip);
        }
    }

    // -------------------------------------------------- engine event bridges

    private void OnFilesFound(int count) => Fx.OnUi(DispatcherQueue, () =>
    {
        StatFiles.Value = count.ToString();
        StatFiles.Badge = Tr("found");
        StatusLine.Text = Trf("files_found", ("count", count));
        AppendLog(Trf("files_found", ("count", count)), LogLevel.Info);
        MainWindow.Current?.SetEngineIndeterminate(true);
    });

    private void OnProgressChanged(int percent) => Fx.OnUi(DispatcherQueue, () =>
    {
        Progress.IsIndeterminate = false;
        Progress.Value = percent;
        PercentText.Text = percent + "%";
        StatTime.Value = $"{_clock.Elapsed.TotalSeconds:0.0}s";
        MainWindow.Current?.SetEngineBusy(true, percent);
    });

    private void OnDuplicatesFound(int count) => Fx.OnUi(DispatcherQueue, () =>
        StatDuplicates.Value = count.ToString());

    private void OnEngineStatus(string message, LogLevel level) => Fx.OnUi(DispatcherQueue, () =>
    {
        StatusLine.Text = message;
        AppendLog(message, level);
    });

    private void OnDryRunFile(string name, string category, string path) => Fx.OnUi(DispatcherQueue, () =>
    {
        _previewEntries.Add(new PreviewEntry(name, category, path));
        AppendLog($"{name}  →  {category}", LogLevel.Info);
    });

    private void OnFileMoved(MoveRecord record) => Fx.OnUi(DispatcherQueue, () =>
    {
        _moves.Add(record);
        var dir = Path.GetDirectoryName(record.Destination);
        if (!string.IsNullOrEmpty(dir)) _createdDirs.Add(dir);
        if (!UndoButton.IsEnabled) UndoButton.IsEnabled = true;
    });

    private void OnCategoryTouched(string category) => Fx.OnUi(DispatcherQueue, () =>
    {
        if (_categories.Add(category))
            StatCategories.Value = _categories.Count.ToString();
    });

    private void OnFolderRecycled(string dir) => Fx.OnUi(DispatcherQueue, () =>
        AppendLog($"{Path.GetFileName(dir)}  →  {Tr("recycle_bin")}", LogLevel.Warning));

    private void AppendLog(string text, LogLevel level)
    {
        var brush = level switch
        {
            LogLevel.Success => SuccessBrush,
            LogLevel.Warning => WarningBrush,
            LogLevel.Error => ErrorBrush,
            _ => InfoBrush,
        };

        _log.Add(new LogLine(DateTime.Now.ToString("HH:mm:ss"), text, brush));
        // Removing one row per line re-indexes every container; trimming in chunks keeps the
        // list cheap while the engine streams hundreds of lines per second.
        if (_log.Count > MaxLogLines + LogTrimSlack)
        {
            var excess = _log.Count - MaxLogLines;
            for (var i = 0; i < excess; i++) _log.RemoveAt(0);
        }
        RequestScroll();
    }

    // ScrollIntoView realises containers, so it runs at most once per UI turn instead of once
    // per line: engine events arrive as separate queue items and collapse into one low-priority
    // pass.
    private void RequestScroll()
    {
        if (_scrollPending) return;
        _scrollPending = true;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            _scrollPending = false;
            if (_log.Count > 0) LogList.ScrollIntoView(_log[^1]);
        });
    }
}
