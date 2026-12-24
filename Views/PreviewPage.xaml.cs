using System.Collections.ObjectModel;
using System.IO;
using FileOrganizerPro.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace FileOrganizerPro.Views;

/// <summary>
/// The dry run rendered the way Explorer renders a folder: a navigation tree of the planned
/// layout and an icon/list/details surface of each folder's contents, drawn with the shell's own
/// pictures. Nothing is written to disk here — Apply re-runs the engine for real.
/// </summary>
public sealed partial class PreviewPage : Page, ILocalizedPage
{
    private enum ViewMode
    {
        Icons,
        List,
        Details,
    }

    private readonly HashSet<string> _expanded = new(StringComparer.OrdinalIgnoreCase);
    private readonly ObservableCollection<PreviewRow> _rows = new();
    private readonly List<PreviewFolder> _history = new();

    private PreviewPlan? _plan;
    private PreviewNode? _selected;
    private PreviewFolder? _crumbFolder;
    private ViewMode _view = ViewMode.Icons;
    private bool _syncing;
    private bool _settingViewItems;
    private double _crumbBudget = double.MinValue;

    public PreviewPage()
    {
        InitializeComponent();
        TreeList.ItemsSource = _rows;
    }

    public void Load(PreviewPlan plan)
    {
        _plan = plan;
        _selected = plan.Root;
        RebuildRows();
        RefreshSurface();
    }

    private static string Tr(string key) => Loc.Get(key, App.Settings.Language);

    private static string Trf(string key, params (string, object)[] values) =>
        Loc.Format(key, App.Settings.Language, values);

    // --------------------------------------------------------------- localisation

    public void ApplyTexts()
    {
        FlowDirection = App.Settings.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        PageTitle.Text = Tr("preview_title");
        PageSubtitle.Text = Tr("preview_sub");
        BackText.Text = Tr("preview_back");
        ApplyText.Text = Tr("preview_apply");
        TreeTitle.Text = Tr("preview_layout");
        HeaderName.Text = Tr("preview_col_name");
        HeaderType.Text = Tr("preview_col_category");
        HeaderSize.Text = Tr("preview_col_size");
        HeaderTo.Text = Tr("preview_col_to");
        ToolTipService.SetToolTip(NavBackButton, Tr("preview_nav_back"));
        ToolTipService.SetToolTip(NavUpButton, Tr("preview_nav_up"));
        StatChip.Text = _plan?.FolderCount.ToString() ?? "0";

        SetViewItems();
        RefreshSurface();
    }

    // ------------------------------------------------------------------- tree

    private void OpenFolder(PreviewFolder folder)
    {
        if (_history.Count == 0 || _history[^1] != folder) _history.Add(folder);
        _selected = folder;

        // Explorer's nav pane opens the branch you navigate into, so its children appear below.
        _expanded.Add(folder.RelativePath);
        for (var parent = folder.Parent; parent is not null; parent = parent.Parent)
            _expanded.Add(parent.RelativePath);

        RebuildRows();
        RefreshSurface();
    }

    private void RebuildRows()
    {
        if (_plan is null) return;

        _syncing = true;
        _rows.Clear();
        AppendRows(_plan.Root, 0, true);
        SelectRow(_selected);
        _syncing = false;
    }

    private void AppendRows(PreviewFolder folder, int depth, bool isRoot)
    {
        var expanded = isRoot || _expanded.Contains(folder.RelativePath);
        _rows.Add(new PreviewRow { Node = folder, Depth = depth, IsFolder = true, Expanded = expanded });
        if (!expanded) return;

        foreach (var child in folder.Folders) AppendRows(child, depth + 1, false);
        foreach (var item in folder.Items)
        {
            _rows.Add(new PreviewRow { Node = item, Depth = depth + 1, IsFolder = false, Expanded = false });
        }
    }

    private void SelectRow(PreviewNode? node)
    {
        if (node is null) return;
        for (var i = 0; i < _rows.Count; i++)
        {
            if (!ReferenceEquals(_rows[i].Node, node)) continue;
            TreeList.SelectedIndex = i;
            TreeList.ScrollIntoView(_rows[i]);
            return;
        }
    }

    /// <summary>Explorer's nav pane: picking a folder shows its contents, picking a file moves to
    /// the folder it lives in and leaves the file selected. Selection carries that, not the click,
    /// so the keyboard and UIA drive it the same way.</summary>
    private void OnTreeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || _plan is null) return;
        var index = TreeList.SelectedIndex;
        if (index < 0 || index >= _rows.Count) return;

        switch (_rows[index].Node)
        {
            case PreviewFolder folder:
                OpenFolder(folder);
                break;

            case PreviewItem item:
                OpenFolder(item.Parent ?? _plan.Root);
                _selected = item;
                RebuildRows();
                break;
        }
    }

    /// <summary>The tree pane shows the 16px glyph, so it asks for its own smaller picture and
    /// never waits on the tiles' thumbnail.</summary>
    private void OnTreeContainerChanged(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.Item is PreviewRow row) row.Node.RequestIcon(PixelsFor(18));
    }

    // -------------------------------------------------------------- navigation

    private void OnNavigateUpClicked(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        var parent = _selected switch
        {
            PreviewFolder folder => folder.Parent,
            PreviewItem item => item.Parent,
            _ => null,
        };
        if (parent is not null) OpenFolder(parent);
    }

    private void OnNavigateBackClicked(object sender, RoutedEventArgs e)
    {
        // The entry being navigated away from is the last one, so drop it and the one before.
        if (_history.Count < 2) return;
        _history.RemoveAt(_history.Count - 1);
        _history.RemoveAt(_history.Count - 1);
        var target = _history[^1];
        _selected = target;
        RebuildRows();
        RefreshSurface();
    }

    private void OnCrumbClicked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: PreviewFolder folder }) OpenFolder(folder);
    }

    private void BuildCrumbs(PreviewFolder folder)
    {
        Crumbs.Children.Clear();
        if (_plan is null) return;
        _crumbFolder = folder;

        var chain = new List<PreviewFolder>();
        for (PreviewFolder? walk = folder; walk is not null; walk = walk.Parent) chain.Insert(0, walk);

        var style = (Style)Resources["CrumbButtonStyle"];
        var separator = (Style)Resources["CrumbSepStyle"];

        // How many levels survive is a question of width, not of count: take the tail of the
        // chain while it still fits and fold everything older behind the marker. The estimates
        // are rough, so the scroll at the bottom is what actually protects the bar.
        const double CrumbPadding = 6;
        const double SeparatorWidth = 12;
        // The folded marker brings its own chevron with it.
        const double FoldWidth = 22;
        const double GlyphWidth = 7;

        // Until the first layout pass the box reports no width, so assume the narrow case; the
        // resize handler rebuilds as soon as the real number is known.
        var budget = CrumbScroll.ActualWidth > 40 ? CrumbScroll.ActualWidth : 112;
        _crumbBudget = budget;
        var labelCap = Math.Max(60, budget - FoldWidth - SeparatorWidth);

        var used = 0d;
        var first = chain.Count;
        for (var i = chain.Count - 1; i >= 0; i--)
        {
            var width = CrumbPadding + GlyphWidth * LabelOf(chain[i]).Length;
            var probe = used
                        + width
                        + (first == chain.Count ? 0 : SeparatorWidth)
                        + (i > 0 ? FoldWidth : 0);
            // The folder you are in stays on the bar even when its name alone blows the budget.
            if (first != chain.Count && probe > budget) break;
            used = probe;
            first = i;
        }
        // The folder you are in never gets dropped, however long its name is.
        first = Math.Min(first, chain.Count - 1);

        if (first > 0) Crumbs.Children.Add(new TextBlock { Style = (Style)Resources["CrumbMoreStyle"] });

        for (var i = first; i < chain.Count; i++)
        {
            // The marker is folded away, not a level of its own, so it still needs the chevron.
            if (i > first || first > 0) Crumbs.Children.Add(new TextBlock { Style = separator });

            var label = new TextBlock
            {
                Text = LabelOf(chain[i]),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = labelCap,
            };
            var crumb = new HyperlinkButton
            {
                Content = label,
                Tag = chain[i],
                Style = style,
            };
            crumb.Click += OnCrumbClicked;
            Crumbs.Children.Add(crumb);
        }

        // The bar is wider than the box for a deep plan; Explorer shows the tail, so do the
        // same. ScrollableWidth only exists after the layout pass, hence the queued hop.
        DispatcherQueue.TryEnqueue(() =>
        {
            var target = CrumbScroll.ScrollableWidth;
            if (target > 0 && !double.IsInfinity(target)) CrumbScroll.ChangeView(target, null, null);
        });
    }

    /// <summary>A drive root has no file name of its own, so it is labelled by the plan path.</summary>
    private string LabelOf(PreviewFolder folder)
    {
        return folder.Name.Length == 0 ? _plan!.RootPath : folder.Name;
    }

    /// <summary>Resizing the window changes how many crumbs fit, so refold the bar. The margin of
    /// tolerance keeps a drag from rebuilding it on every pixel.</summary>
    private void OnCrumbBoxResized(object sender, SizeChangedEventArgs e)
    {
        if (_crumbFolder is not null && Math.Abs(e.NewSize.Width - _crumbBudget) > 8) BuildCrumbs(_crumbFolder);
    }

    // ------------------------------------------------------------ view surface

    private void SetViewItems()
    {
        _settingViewItems = true;
        ViewCombo.Items.Clear();
        ViewCombo.Items.Add(Tr("preview_view_icons"));
        ViewCombo.Items.Add(Tr("preview_view_list"));
        ViewCombo.Items.Add(Tr("preview_view_details"));
        ViewCombo.SelectedIndex = (int)_view;
        _settingViewItems = false;
    }

    private void OnViewChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_settingViewItems || ViewCombo.SelectedIndex < 0) return;
        _view = (ViewMode)ViewCombo.SelectedIndex;
        ApplyViewMode();
    }

    private void ApplyViewMode()
    {
        var list = (List<PreviewNode>?)ItemList.ItemsSource;

        switch (_view)
        {
            case ViewMode.Icons:
                IconGrid.Visibility = Visibility.Visible;
                ItemList.Visibility = Visibility.Collapsed;
                ColumnHeader.Visibility = Visibility.Collapsed;
                break;

            case ViewMode.List:
                IconGrid.Visibility = Visibility.Collapsed;
                ItemList.Visibility = Visibility.Visible;
                ColumnHeader.Visibility = Visibility.Collapsed;
                ItemList.ItemsPanel = (ItemsPanelTemplate)Resources["WrapPanelTemplate"];
                ItemList.ItemTemplate = (DataTemplate)Resources["ListRowTemplate"];
                break;

            case ViewMode.Details:
                IconGrid.Visibility = Visibility.Collapsed;
                ItemList.Visibility = Visibility.Visible;
                ColumnHeader.Visibility = Visibility.Visible;
                ItemList.ItemsPanel = (ItemsPanelTemplate)Resources["StackPanelTemplate"];
                ItemList.ItemTemplate = (DataTemplate)Resources["DetailRowTemplate"];
                break;
        }

        if (list is not null) ItemList.ItemsSource = list;
    }

    private void OnItemClick(object sender, ItemClickEventArgs e)
    {
        switch (e.ClickedItem)
        {
            case PreviewFolder folder:
                OpenFolder(folder);
                break;

            case PreviewItem item:
                _selected = item;
                RebuildRows();
                break;
        }
    }

    /// <summary>Explorer semantics: the click that lands the double-click already selected the
    /// item, so the selected node is the one to open — no hit-testing needed.</summary>
    private void OnSurfaceDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (e.Handled || _selected is not PreviewItem item) return;
        if (ShellInterop.Open(item.SourcePath)) e.Handled = true;
    }

    private void OnSurfaceContainerChanged(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.Item is PreviewNode node) node.RequestThumb(PixelsFor(92));
    }

    private void RefreshSurface()
    {
        if (_plan is null) return;

        var folder = _selected switch
        {
            PreviewFolder f => f,
            PreviewItem i => i.Parent ?? _plan.Root,
            _ => _plan.Root,
        };

        var tiles = new List<PreviewNode>();
        tiles.AddRange(folder.Folders);
        tiles.AddRange(folder.Items);
        IconGrid.ItemsSource = tiles;
        ItemList.ItemsSource = tiles;

        PathLine.Text = folder.RelativePath.Length == 0
            ? _plan.RootPath
            : Path.Combine(_plan.RootPath, folder.RelativePath);
        StatsLine.Text = Trf("preview_stats",
            ("files", Counted(folder.FileCount, "preview_file_one", "preview_files_word")),
            ("folders", Counted(folder.DescendantFolderCount, "preview_folder_one", "preview_folders_word")));

        BuildCrumbs(folder);
        NavUpButton.IsEnabled = folder.Parent is not null;
        NavBackButton.IsEnabled = _history.Count > 1;
    }

    private static string Counted(int count, string oneKey, string manyKey) =>
        $"{count} {Tr(count == 1 ? oneKey : manyKey)}";

    /// <summary>Physical pixels for a logical size: the shell decodes at the true DPI so tiles
    /// stay crisp on a scaled display instead of being stretched by XAML.</summary>
    private int PixelsFor(double logical)
    {
        var scale = XamlRoot?.RasterizationScale ?? 1;
        return (int)Math.Ceiling(logical * (scale <= 0 ? 1 : scale));
    }

    // ------------------------------------------------------- confirm / dismiss

    private void OnLeaveClicked(object sender, RoutedEventArgs e) => MainWindow.Current?.LeavePreview(null);

    private void OnApplyClicked(object sender, RoutedEventArgs e)
    {
        if (_plan is null) return;
        MainWindow.Current?.LeavePreview(_plan.Request);
    }
}
