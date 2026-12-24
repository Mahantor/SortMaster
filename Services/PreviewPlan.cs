using System.ComponentModel;
using System.Globalization;
using System.IO;
using Microsoft.UI.Xaml.Media;

namespace FileOrganizerPro.Services;

/// <summary>Anything the preview can show: a planned folder or a file inside it.</summary>
public abstract class PreviewNode : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs ThumbArgs = new(nameof(Thumb));
    private static readonly PropertyChangedEventArgs IconArgs = new(nameof(Icon));

    private FontFamily? _kindFont;
    private ImageSource? _thumb;
    private ImageSource? _icon;
    private bool _thumbRequested;
    private bool _iconRequested;

    public string Name { get; init; } = "";
    public PreviewFolder? Parent { get; init; }

    /// <summary>Short badge rendered on tree rows and tiles.</summary>
    public abstract string KindText { get; }

    /// <summary>Folder badges are icon-font glyphs, file badges are plain text.</summary>
    public FontFamily KindFont => _kindFont ??= CreateKindFont();

    /// <summary>Where the shell reads the picture from. Empty when there is nothing to read,
    /// which leaves the text badge on the tile.</summary>
    public abstract string PicturePath { get; }

    /// <summary>Planned location shown in the Details column: a folder is itself, a file is the
    /// folder it lands in, relative to the scanned root.</summary>
    public abstract string Destination { get; }

    /// <summary>Details column "Type": the planned category for a file, "Folder" for a folder.</summary>
    public abstract string CategoryText { get; }

    /// <summary>Content-area picture: a real thumbnail for the types Explorer previews, the
    /// per-class icon otherwise. Null until the shell decode lands, which is when the badge shows.</summary>
    public ImageSource? Thumb
    {
        get => _thumb;
        private set
        {
            if (_thumb is not null || value is null) return;
            _thumb = value;
            PropertyChanged?.Invoke(this, ThumbArgs);
        }
    }

    /// <summary>Small icon for the navigation tree, kept separate so the pane can show the
    /// 16px glyph while the tiles wait on a much larger thumbnail.</summary>
    public ImageSource? Icon
    {
        get => _icon;
        private set
        {
            if (_icon is not null || value is null) return;
            _icon = value;
            PropertyChanged?.Invoke(this, IconArgs);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Always rendered; a decoded picture is opaque and simply covers it, while a
    /// broken image leaves the badge visible underneath.</summary>
    public virtual string BadgeText => KindText;

    /// <summary>Secondary tile line: file size, or how many files a folder holds.</summary>
    public abstract string SubText { get; }

    /// <summary>Kicked off when a container for this node is realised, so a folder with
    /// thousands of files only decodes the pictures the user actually scrolls past.</summary>
    public void RequestThumb(int pixel)
    {
        if (_thumbRequested) return;
        _thumbRequested = true;
        if (PicturePath.Length == 0) return;
        _ = FillThumbAsync(pixel);
    }

    public void RequestIcon(int pixel)
    {
        if (_iconRequested) return;
        _iconRequested = true;
        if (PicturePath.Length == 0) return;
        _ = FillIconAsync(pixel);
    }

    /// <summary>Planned folders ask for the shell's class picture instead of a thumbnail, which is
    /// what would otherwise paint the first picture inside the folder peeking out of the glyph.</summary>
    protected virtual bool IconOnlyPicture => false;

    private async Task FillThumbAsync(int pixel)
    {
        Thumb = await ShellImages.GetAsync(PicturePath, pixel, IconOnlyPicture);
    }

    private async Task FillIconAsync(int pixel)
    {
        Icon = await ShellImages.GetAsync(PicturePath, pixel, iconOnly: true);
    }

    protected abstract FontFamily CreateKindFont();
}

public sealed class PreviewFolder : PreviewNode
{
    private static readonly string FolderGlyph = ((char)0xE8B7).ToString();

    /// <summary>Destination path relative to the scanned folder, using '\' separators.</summary>
    public string RelativePath { get; init; } = "";

    public List<PreviewFolder> Folders { get; } = new();
    public List<PreviewItem> Items { get; } = new();

    public int FileCount => Items.Count + Folders.Sum(f => f.FileCount);

    public int DescendantFolderCount => Folders.Count + Folders.Sum(f => f.DescendantFolderCount);

    public override string KindText => FolderGlyph;

    /// <summary>A planned folder is not on disk yet, so it wears the shell's default folder
    /// picture rather than a glyph borrowed from some other folder.</summary>
    public override string PicturePath => ShellImages.StockFolderSource;

    protected override bool IconOnlyPicture => true;

    public override string Destination => RelativePath.Length == 0 ? Name : RelativePath;

    public override string CategoryText => Loc.Get("preview_folder_type", App.Settings.Language);

    public override string SubText =>
        $"{FileCount} {Loc.Get(FileCount == 1 ? "preview_file_one" : "preview_files_word", App.Settings.Language)}";

    public override string ToString() => Name;

    protected override FontFamily CreateKindFont() =>
        new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

    public IEnumerable<PreviewNode> Children
    {
        get
        {
            foreach (var folder in Folders) yield return folder;
            foreach (var item in Items) yield return item;
        }
    }
}

public sealed class PreviewItem : PreviewNode
{
    private long? _size;

    public string SourcePath { get; init; } = "";
    public string DestinationPath { get; init; } = "";
    public string Extension { get; init; } = "";
    public string Category { get; init; } = "";

    public long Size => _size ??= ReadSize();

    public override string PicturePath => SourcePath;

    /// <summary>A file is planned into its folder, so it borrows that folder's location.</summary>
    public override string Destination => Parent?.Destination ?? "";

    public override string CategoryText => Category;

    public override string SubText => SizeFormatter.Readable(Size);

    public override string ToString() => Name;

    public override string KindText =>
        Extension.Length > 1 ? Extension[1..].ToUpperInvariant() : "FILE";

    /// <summary>Types the shell previews as pixels rather than as an icon.</summary>
    public bool IsRasterImage =>
        Extension is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".gif" or ".tif" or ".tiff"
            or ".webp" or ".heic" or ".heif";

    protected override FontFamily CreateKindFont() =>
        (FontFamily)Microsoft.UI.Xaml.Application.Current.Resources["AppFont"];

    private long ReadSize()
    {
        try { return new FileInfo(SourcePath).Length; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return 0; }
    }
}

/// <summary>One file the dry run offered to move.</summary>
public sealed record PreviewEntry(string Name, string Display, string SourcePath);

/// <summary>
/// A row of the flattened tree pane. WinUI has no hierarchical data template, so the
/// tree is rendered as an indented list that is rebuilt whenever a folder toggles —
/// the same trick the Explorer navigation pane uses.
/// </summary>
public sealed class PreviewRow
{
    private static readonly string ChevronOpen = ((char)0xE70D).ToString();
    private static readonly string ChevronClosed = ((char)0xE76C).ToString();

    // Plain setters rather than required members: the WinUI XAML compiler cannot read
    // the required-member metadata and fails the whole page code generation.
    public PreviewNode Node { get; set; } = null!;
    public int Depth { get; set; }
    public bool IsFolder { get; set; }
    public bool Expanded { get; set; }

    public string Name => Node.Name;
    public string Kind => Node.KindText;
    public FontFamily KindFont => Node.KindFont;
    public double Indent => 4 + Depth * 15;
    public Microsoft.UI.Xaml.Thickness RowMargin => new(Indent, 2, 0, 2);
    public string Chevron => IsFolder ? (Expanded ? ChevronOpen : ChevronClosed) : "";
    public string Count => IsFolder ? ((PreviewFolder)Node).FileCount.ToString() : "";

    /// <summary>ListView items surface ToString as their UIA name, so keep it human.</summary>
    public override string ToString() => Name;
}

/// <summary>
/// The planned folder layout a dry run produced, shaped like the Explorer tree the user
/// will see after applying: every file hangs under its own real destination folder.
/// </summary>
public sealed class PreviewPlan
{
    // XamlTypeInformation instantiates every type reachable from a page, so none of
    // these may be required members — the object generator cannot set them.
    public PreviewFolder Root { get; set; } = new();
    public string RootPath { get; set; } = "";
    public OrganizeRequest? Request { get; set; }

    public int FileCount => Root.FileCount;

    public int FolderCount { get; set; }

    public static PreviewPlan Build(string rootPath, OrganizeRequest request, IEnumerable<PreviewEntry> entries)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootPath));

        var tree = new PreviewFolder { Name = Path.GetFileName(root), RelativePath = "" };
        var folders = new Dictionary<string, PreviewFolder>(StringComparer.OrdinalIgnoreCase) { [""] = tree };
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in entries)
        {
            var relative = DestinationRelativeTo(root, entry, request);
            var folder = tree;
            var path = "";

            foreach (var segment in relative.Split('\\', '/', StringSplitOptions.RemoveEmptyEntries))
            {
                path = path.Length == 0 ? segment : path + "\\" + segment;
                if (!folders.TryGetValue(path, out var child))
                {
                    child = new PreviewFolder
                    {
                        Name = segment,
                        RelativePath = path,
                        Parent = folder,
                    };
                    folder.Folders.Add(child);
                    folders[path] = child;
                }
                folder = child;
            }

            // The same source file can only be offered once; guard against duplicates
            // so a re-run never lists a file twice.
            if (!seen.Add(entry.SourcePath + "|" + folder.RelativePath)) continue;

            folder.Items.Add(new PreviewItem
            {
                Name = entry.Name,
                SourcePath = entry.SourcePath,
                DestinationPath = Path.Combine(folder.RelativePath.Length == 0
                    ? root
                    : Path.Combine(root, folder.RelativePath), entry.Name),
                Extension = Path.GetExtension(entry.Name).ToLowerInvariant(),
                Category = entry.Display,
                Parent = folder,
            });
        }

        foreach (var node in folders.Values)
        {
            node.Folders.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            node.Items.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        }

        return new PreviewPlan
        {
            Root = tree,
            RootPath = root,
            Request = request,
            FolderCount = folders.Count - 1,
        };
    }

    private static string DestinationRelativeTo(string root, PreviewEntry entry, OrganizeRequest request)
    {
        var category = entry.Display.Replace('/', Path.DirectorySeparatorChar);
        var destDir = request.FlattenToRoot
            ? Path.Combine(root, category)
            : Path.Combine(Path.GetDirectoryName(entry.SourcePath) ?? root, category);
        var relative = Path.GetRelativePath(root, destDir);
        return relative.StartsWith("..", StringComparison.Ordinal) ? entry.Display : relative;
    }
}

public static class SizeFormatter
{
    private static readonly string[] Units = { "B", "KB", "MB", "GB", "TB" };

    public static string Readable(long bytes)
    {
        if (bytes <= 0) return "0 B";
        var value = (double)bytes;
        var unit = 0;
        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return string.Create(CultureInfo.CurrentCulture, $"{value:0.#} {Units[unit]}");
    }
}
