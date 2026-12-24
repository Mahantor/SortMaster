using System.IO;
using System.Security.Cryptography;

namespace FileOrganizerPro.Services;

public enum LogLevel { Info, Success, Warning, Error }

public sealed record MoveRecord(string Source, string Destination);

public sealed class OrganizeRequest
{
    public required string SourcePath { get; init; }
    public required Dictionary<string, List<string>> Formats { get; init; }
    public required bool DryRun { get; init; }
    public required bool DetectDuplicates { get; init; }
    public string Language { get; init; } = "en";

    // Off by default: everything keeps landing next to where it was found.
    public bool FlattenToRoot { get; init; }
}

public sealed class OrganizeResult
{
    public int TotalFiles;
    public int Processed;
    public int Duplicates;
    public int RecycledFolders;
    public bool Cancelled;
    public TimeSpan Elapsed;
    public Dictionary<string, int> ByCategory { get; } = new();
    public List<MoveRecord> Moves { get; } = new();
}

/// <summary>
/// Categorises, de-duplicates and moves files. Mirrors the Python engine:
/// files land in category folders next to themselves, Programs split per
/// platform, short videos land in Videos\clip, SHA-256 matches in Duplicates.
/// The whole tree is always walked — the target folder and every subfolder
/// inside it. With FlattenToRoot every category folder lives under the scan
/// root instead, and folders left behind empty go to the Recycle Bin.
/// </summary>
public sealed class OrganizerEngine
{
    private const int HashChunkSize = 65536;
    private const long HashMaxBytes = 10 * 1024 * 1024;
    private const long ClipThresholdSeconds = 900;

    // Extension-less names (README, LICENSE, Makefile, .env) match no format rule, so instead of
    // being left behind they collect in one folder of their own.
    private const string NoExtensionCategory = "Others";

    // Quarantine for SHA-256 matches. Never re-sorted: once a file is filed here it stays,
    // even when a later run walks the folder above it.
    private const string DuplicatesCategory = "Duplicates";

    public event Action<int>? FilesFound;
    public event Action<int>? ProgressChanged;
    public event Action<int>? DuplicatesFound;
    public event Action<string, LogLevel>? Status;
    public event Action<string, string, string>? DryRunFile;      // name, category, path
    public event Action<MoveRecord>? FileMoved;
    public event Action<string>? FolderRecycled;
    public event Action<string>? CategoryTouched;

    private readonly Dictionary<string, int> _stats = new();
    private readonly Dictionary<string, string> _hashes = new();

    // Folders and files this run produced. The walk creates its destinations inside the tree
    // it is scanning, so without this guard it descends into them and re-sorts its own output
    // forever (Documents\Duplicates\Duplicates\…). Anything older than this run is still
    // walked on purpose (see SkipWalkDir): that is where stranded files from a previous run
    // wait. Files already sitting in their own destination are recognised by Filed and left
    // alone, and _ownFiles additionally shields anything moved a moment ago.
    private readonly HashSet<string> _ownDirs = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _ownFiles = new(StringComparer.OrdinalIgnoreCase);

    // Top-level names this tool organises into. Flattened runs must never recycle the root
    // copy of them, whether this run created it or a previous one did (see SkipDir).
    private readonly HashSet<string> _categoryNames = new(StringComparer.OrdinalIgnoreCase);

    private string _root = "";
    private OrganizeRequest _req = null!;
    private int _total;
    private int _processed;
    private int _duplicates;
    private int _lastPercent = -1;
    private long _lastTick;

    public async Task<OrganizeResult> RunAsync(OrganizeRequest request, CancellationToken token)
    {
        _req = request;
        _processed = 0;
        _duplicates = 0;
        _lastPercent = -1;
        _lastTick = 0;
        _stats.Clear();
        _hashes.Clear();
        _ownDirs.Clear();
        _ownFiles.Clear();
        _categoryNames.Clear();
        foreach (var category in request.Formats.Keys) _categoryNames.Add(category);
        _categoryNames.Add(NoExtensionCategory);
        _categoryNames.Add(DuplicatesCategory);

        var result = new OrganizeResult();
        var sw = System.Diagnostics.Stopwatch.StartNew();

        if (!Directory.Exists(request.SourcePath))
        {
            Status?.Invoke(Loc.Get("path_error", request.Language), LogLevel.Error);
            result.Elapsed = sw.Elapsed;
            return result;
        }

        var source = request.SourcePath;
        _root = Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar);
        _total = await Task.Run(() => CountFiles(source, token), token).ConfigureAwait(false);
        result.TotalFiles = _total;
        FilesFound?.Invoke(_total);

        var modeKey = request.DryRun ? "preview_start" : "starting_org";
        Status?.Invoke(Loc.Get(modeKey, request.Language) + "…", LogLevel.Info);

        await Task.Run(() => OrganizeFolder(source, result, token), token).ConfigureAwait(false);

        if (request.FlattenToRoot && !request.DryRun)
        {
            var recycled = await Task.Run(() => RecycleEmptyFolders(token), token).ConfigureAwait(false);
            result.RecycledFolders = recycled;
            if (recycled > 0)
                Status?.Invoke(Loc.Format("folders_recycled", request.Language, ("count", recycled)),
                    LogLevel.Success);
        }
        else if (request.FlattenToRoot)
        {
            Status?.Invoke(Loc.Get("flatten_preview_note", request.Language), LogLevel.Warning);
        }

        sw.Stop();
        result.Elapsed = sw.Elapsed;
        result.Cancelled = token.IsCancellationRequested;

        var doneKey = token.IsCancellationRequested
            ? "stopped"
            : request.DryRun ? "done_preview" : "done_org";
        Status?.Invoke(
            Loc.Format(doneKey, request.Language, ("count", _processed)),
            token.IsCancellationRequested ? LogLevel.Warning : LogLevel.Success);

        foreach (var (category, count) in _stats)
            result.ByCategory[category] = count;
        result.Processed = _processed;
        result.Duplicates = _duplicates;
        return result;
    }

    private int CountFiles(string path, CancellationToken token)
    {
        var total = 0;
        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(path);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return 0;
        }

        foreach (var _ in files) total++;

        foreach (var dir in SafeEnumerateDirectories(path))
        {
            if (token.IsCancellationRequested) break;
            if (SkipWalkDir(path, dir)) continue;
            total += CountFiles(dir, token);
        }
        return total;
    }

    /// <summary>Folders this run created: never walked back into while organising or
    /// counting, and never recycled afterwards.</summary>
    private bool SkipCreatedDir(string dir) => _ownDirs.Contains(Path.GetFullPath(dir));

    /// <summary>The only folder a flattened run never walks: Duplicates is quarantine, and
    /// re-sorting it would pull settled duplicates back into the scan. Every other
    /// root-level folder is walked even when it carries a category name from a previous run —
    /// that is where stranded files wait (Programs\loose.apk). A file already sitting in its
    /// own destination is recognised by <see cref="Filed"/> and left alone, so no twin
    /// folders (Documents\Documents) can grow.</summary>
    private bool SkipWalkDir(string parent, string dir) =>
        SkipCreatedDir(dir)
        || _req.FlattenToRoot && IsRoot(parent)
            && string.Equals(Path.GetFileName(dir), DuplicatesCategory, StringComparison.OrdinalIgnoreCase);

    /// <summary>Root-level category and platform folders are the destination of a flattened
    /// run, so the recycle sweep never takes them — even when this run did not create them.
    /// The organiser itself still walks them (see <see cref="SkipWalkDir"/>).</summary>
    private bool SkipDir(string parent, string dir) =>
        SkipCreatedDir(dir)
        || _req.FlattenToRoot && IsRoot(parent) && _categoryNames.Contains(Path.GetFileName(dir));

    private bool IsRoot(string path) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)),
            _root, StringComparison.OrdinalIgnoreCase);

    /// <summary>Where a file found in <paramref name="folder"/> is filed: beside itself, or
    /// under the scan root when flattening.</summary>
    private string DestBase(string folder) => _req.FlattenToRoot ? _root : folder;

    private void OrganizeFolder(string path, OrganizeResult result, CancellationToken token)
    {
        foreach (var file in SafeEnumerateFiles(path))
        {
            if (token.IsCancellationRequested) return;
            HandleFile(file, path, result, token);
        }

        foreach (var dir in SafeEnumerateDirectories(path))
        {
            if (token.IsCancellationRequested) return;
            if (SkipWalkDir(path, dir)) continue;
            OrganizeFolder(dir, result, token);
        }
    }

    private void HandleFile(string file, string folder, OrganizeResult result, CancellationToken token)
    {
        if (_ownFiles.Contains(Path.GetFullPath(file))) return;

        var extension = Path.GetExtension(file);
        var category = extension.Length == 0 ? NoExtensionCategory : GetCategory(extension);
        if (category is null) return;

        var name = Path.GetFileName(file);
        var resolved = ResolveCategory(category, file);
        var display = resolved.Display;
        var rel = display.Replace('/', Path.DirectorySeparatorChar);
        var dupDir = Path.Combine(DestBase(folder), "Duplicates");

        if (Filed(folder, Path.Combine(DestBase(folder), rel), rel) || Filed(folder, dupDir, "Duplicates")) return;

        if (_req.DryRun)
        {
            Bump(display);
            _processed++;
            DryRunFile?.Invoke(name, display, file);
            ReportProgress();
            return;
        }

        if (_req.DetectDuplicates)
        {
            var hash = ComputeHash(file);
            if (hash is not null)
            {
                if (_hashes.ContainsKey(hash))
                {
                    _duplicates++;
                    DuplicatesFound?.Invoke(_duplicates);
                    var dupTarget = UniquePath(dupDir, name);
                    if (TryMove(file, dupTarget, result))
                    {
                        Bump("Duplicates");
                        _processed++;
                        Status?.Invoke(
                            Loc.Format("duplicate_found", _req.Language, ("name", name)), LogLevel.Warning);
                    }
                    ReportProgress();
                    return;
                }
                _hashes[hash] = file;
            }
        }

        var target = UniquePath(Path.Combine(DestBase(folder), rel), name);
        if (!TryMove(file, target, result))
        {
            ReportProgress();
            return;
        }

        _processed++;
        Bump(display);
        if (display.StartsWith("Duplicates", StringComparison.Ordinal))
        {
            Status?.Invoke(Loc.Format("duplicate_found", _req.Language, ("name", name)), LogLevel.Warning);
        }
        else if (category == "Programs" && resolved.Platform is not null)
        {
            Status?.Invoke(Loc.Format("platform_sort", _req.Language,
                ("name", name), ("platform", resolved.Platform)), LogLevel.Info);
        }
        else if (category == "Videos" && resolved.Duration is long seconds)
        {
            Status?.Invoke(Loc.Format("video_clip", _req.Language,
                ("name", name), ("duration", seconds)), LogLevel.Info);
        }
        else
        {
            Status?.Invoke($"✓ {name} → {display}", LogLevel.Success);
        }
        ReportProgress();
    }

    /// <summary>True when the file already sits in the folder this rule would move it into, so
    /// re-running over organised output leaves it alone instead of nesting another level. The
    /// scan root never counts, otherwise pointing the tool at a folder literally named
    /// "Documents" would skip everything in it.</summary>
    private bool AlreadyOrganised(string folder, string destRelative)
    {
        var current = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar);
        if (string.Equals(current, _root, StringComparison.OrdinalIgnoreCase)) return false;

        var parts = destRelative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        for (var i = parts.Length - 1; i >= 0; i--)
        {
            if (!string.Equals(Path.GetFileName(current), parts[i], StringComparison.OrdinalIgnoreCase)) return false;
            var parent = Path.GetDirectoryName(current);
            if (parent is null) return false;
            current = parent;
        }
        return true;
    }

    /// <summary>Guard for the one case that stalls a move: the file already being in its own
    /// destination. Nested runs compare by suffix (see <see cref="AlreadyOrganised"/>); a
    /// flattened run files everything at the root, so only an exact directory match counts.</summary>
    private bool Filed(string folder, string destDir, string destRelative) =>
        _req.FlattenToRoot
            ? string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)),
                Path.TrimEndingDirectorySeparator(destDir), StringComparison.OrdinalIgnoreCase)
            : AlreadyOrganised(folder, destRelative);

    private bool TryMove(string source, string target, OrganizeResult result)
    {
        try
        {
            var dir = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(dir)) EnsureDirectory(dir!);
            File.Move(source, target, overwrite: false);
            _ownFiles.Add(Path.GetFullPath(target));
            var record = new MoveRecord(source, target);
            result.Moves.Add(record);
            FileMoved?.Invoke(record);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            Status?.Invoke($"✗ {Path.GetFileName(source)}: Permission denied", LogLevel.Error);
            return false;
        }
        catch (IOException ex)
        {
            Status?.Invoke($"✗ {Path.GetFileName(source)}: {ex.Message}", LogLevel.Error);
            return false;
        }
    }

    /// <summary>Create a destination folder and remember every level that did not exist before,
    /// so the walk treats its own output as off limits. A folder that was already there belongs
    /// to the user and is still scanned.</summary>
    private void EnsureDirectory(string dir)
    {
        var full = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar);
        if (Directory.Exists(full)) return;

        var missing = new List<string>();
        for (var current = full; current.Length > 0; current = Path.GetDirectoryName(current) ?? "")
        {
            if (Directory.Exists(current) || _ownDirs.Contains(current)
                || string.Equals(current, _root, StringComparison.OrdinalIgnoreCase)) break;
            missing.Add(current);
        }

        Directory.CreateDirectory(full);
        foreach (var created in missing) _ownDirs.Add(created);
    }

    /// <summary>Sweep the flattened tree for folders the run emptied out and hand them to the
    /// Recycle Bin. Anything still holding a file survives, which is what protects the names no
    /// rule matched — those are deliberately left where they are. SHFileOperation wants an STA
    /// thread, hence the dedicated one rather than the caller's pool thread.</summary>
    private int RecycleEmptyFolders(CancellationToken token)
    {
        if (!ShellInterop.RecycleBinAvailable(_root))
        {
            Status?.Invoke(Loc.Get("recycle_unavailable", _req.Language), LogLevel.Warning);
            return 0;
        }

        var deleted = 0;
        var thread = new Thread(() => deleted = SweepEmptyFolders(token)) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return deleted;
    }

    private int SweepEmptyFolders(CancellationToken token)
    {
        var dirs = new List<string>();
        CollectDirs(_root, dirs, token);

        var deleted = 0;
        // Deepest first, so a parent is only tested once every child had the chance to empty.
        foreach (var dir in dirs.OrderByDescending(PathDepth))
        {
            if (token.IsCancellationRequested) break;
            if (IsRoot(dir) || !IsEmpty(dir)) continue;
            if (!ShellInterop.RecycleFolder(dir)) continue;
            FolderRecycled?.Invoke(dir);
            deleted++;
        }
        return deleted;
    }

    private void CollectDirs(string path, List<string> dirs, CancellationToken token)
    {
        foreach (var dir in SafeEnumerateDirectories(path))
        {
            if (token.IsCancellationRequested) return;
            if (SkipDir(path, dir)) continue;
            dirs.Add(dir);
            CollectDirs(dir, dirs, token);
        }
    }

    private static bool IsEmpty(string dir)
    {
        try
        {
            return !Directory.EnumerateFileSystemEntries(dir).Any();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    private static int PathDepth(string path) =>
        path.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries).Length;

    private (string Root, string Sub) SplitDisplay(string display)
    {
        var i = display.IndexOf('/');
        return i < 0 ? (display, "") : (display[..i], display[(i + 1)..]);
    }

    private (string Display, string? Platform, long? Duration) ResolveCategory(string category, string file)
    {
        if (category == "Programs")
        {
            var platform = AppSettingsStore.GetPlatformForExtension(Path.GetExtension(file));
            return platform is not null and not "Other"
                ? ($"Programs/{platform}", platform, null)
                : ("Programs", null, null);
        }

        if (category == "Videos")
        {
            var duration = ShellInterop.GetVideoDurationSeconds(file);
            return duration is >= 0 and <= ClipThresholdSeconds
                ? ("Videos/clip", null, duration)
                : ("Videos", null, duration);
        }

        return (category, null, null);
    }

    private string? GetCategory(string extension)
    {
        var ext = extension.Trim().ToLowerInvariant();
        foreach (var (category, extensions) in _req.Formats)
        {
            foreach (var candidate in extensions)
            {
                if (string.Equals(candidate.Trim().ToLowerInvariant(), ext, StringComparison.Ordinal))
                    return category;
            }
        }
        return null;
    }

    private static string UniquePath(string folder, string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        var candidate = Path.Combine(folder, fileName);
        var counter = 1;
        while (File.Exists(candidate) || Directory.Exists(candidate))
        {
            candidate = Path.Combine(folder, $"{stem}_{counter}{ext}");
            counter++;
        }
        return candidate;
    }

    private static string? ComputeHash(string file)
    {
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, HashChunkSize);
            using var sha = SHA256.Create();
            var buffer = new byte[HashChunkSize];
            long read = 0;
            int n;
            while (read < HashMaxBytes && (n = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                sha.TransformBlock(buffer, 0, n, null, 0);
                read += n;
            }
            sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            return Convert.ToHexString(sha.Hash!);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void Bump(string display)
    {
        var (root, _) = SplitDisplay(display);
        _stats.TryGetValue(root, out var count);
        _stats[root] = count + 1;
        CategoryTouched?.Invoke(root);
    }

    private void ReportProgress()
    {
        if (_total <= 0) return;
        var percent = Math.Min(100, (int)((long)_processed * 100 / _total));
        var stamp = Environment.TickCount64;
        if (percent == _lastPercent && stamp - _lastTick < 120) return;
        _lastPercent = percent;
        _lastTick = stamp;
        ProgressChanged?.Invoke(percent);
    }

    private static IEnumerable<string> SafeEnumerateFiles(string path)
    {
        try
        {
            return Directory.EnumerateFiles(path).ToList();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return Array.Empty<string>();
        }
    }

    private static IEnumerable<string> SafeEnumerateDirectories(string path)
    {
        try
        {
            return Directory.EnumerateDirectories(path).ToList();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return Array.Empty<string>();
        }
    }
}
