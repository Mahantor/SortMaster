using System.IO;
using System.Runtime.InteropServices;

namespace FileOrganizerPro.Services;

/// <summary>
/// The shell's folder dialog, asked straight from the common item dialog instead of through
/// WinUI's picker wrapper. The wrapper opens with nothing highlighted and leaves the accept
/// button dead; the dialog itself accepts the folder that is on screen.
/// </summary>
public static class FolderBrowser
{
    private const string FileOpenDialogClsid = "DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7";

    /// <summary>The class hands out its default interface and nothing else: asking for plain
    /// IFileDialog at creation time is answered with E_NOINTERFACE, so the dialog is created as
    /// IFileOpenDialog, whose vtable is IFileDialog's plus two slots at the end.</summary>
    private const string FileOpenDialogIid = "D57C7288-D4AD-4768-BE02-9D969532D960";
    private const uint ClsctxInprocServer = 1;

    /// <summary>FOS_PICKFOLDERS is 0x20 and FOS_FORCEFILESYSTEM is 0x40. Setting 0x40 alone,
    /// which is what the names look like they should do, yields an ordinary file dialog with a
    /// "File name" box - the shell silently ignores a bits combination it was never given.</summary>
    private const uint FosPickFolders = 0x20;
    private const uint FosForceFilesystem = 0x40;

    private const uint SigdnFilePath = 0x80058000;

    /// <summary>Modal, so call it from the UI thread. Null when the user cancels or COM refuses.</summary>
    public static string? Pick(IntPtr owner, string? startPath)
    {
        var iid = new Guid(FileOpenDialogIid);
        if (CoCreateInstance(in FileOpenDialogClsidGuid, IntPtr.Zero, ClsctxInprocServer, in iid,
                out object? com) != 0 || com is not IFileDialog dialog)
        {
            return null;
        }

        IShellItem? startItem = null;
        try
        {
            dialog.SetOptions(FosPickFolders | FosForceFilesystem);

            startItem = Parse(ResolveStart(startPath));
            if (startItem is not null) dialog.SetFolder(startItem);

            if (dialog.Show(owner) != 0) return null;

            var path = ResultPath(dialog);
            return path is { Length: > 0 } && Directory.Exists(path) ? path : null;
        }
        catch (COMException)
        {
            return null;
        }
        finally
        {
            Marshal.ReleaseComObject(dialog);
            if (startItem is not null) Marshal.ReleaseComObject(startItem);
        }
    }

    /// <summary>Nothing highlighted still means "the folder on screen", so a dialog that hands
    /// back no result is answered by the folder it is showing instead of dropping the pick.</summary>
    private static string? ResultPath(IFileDialog dialog)
    {
        if (dialog.GetResult(out var picked) == 0)
        {
            try
            {
                if (PathOf(picked) is { Length: > 0 } path) return path;
            }
            finally
            {
                if (picked is not null) Marshal.ReleaseComObject(picked);
            }
        }

        if (dialog.GetFolder(out var shown) == 0)
        {
            try
            {
                return PathOf(shown);
            }
            finally
            {
                if (shown is not null) Marshal.ReleaseComObject(shown);
            }
        }

        return null;
    }

    private static readonly Guid FileOpenDialogClsidGuid = new(FileOpenDialogClsid);

    /// <summary>Where the dialog opens: the path already in the box, then Downloads, then home.</summary>
    private static string ResolveStart(string? startPath)
    {
        if (startPath is { Length: > 0 } && Directory.Exists(startPath)) return startPath;

        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads");
        return Directory.Exists(downloads) ? downloads : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    }

    private static IShellItem? Parse(string path)
    {
        var iid = new Guid(ShellItemIid);
        return SHCreateItemFromParsingName(path, IntPtr.Zero, in iid, out var item) == 0 ? item : null;
    }

    private static string? PathOf(IShellItem? item)
    {
        if (item is null) return null;
        return item.GetDisplayName(SigdnFilePath, out var name) == 0 ? name : null;
    }

    private const string ShellItemIid = "43826D1E-E718-42EE-BC55-A1E261C37BFE";

    [ComImport]
    [Guid(ShellItemIid)]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        [PreserveSig]
        int BindToHandler(IntPtr bindContext, in Guid handlerId, in Guid riid, out IntPtr result);

        [PreserveSig]
        int GetParent(out IShellItem? parent);

        [PreserveSig]
        int GetDisplayName(uint displayNameKind, [MarshalAs(UnmanagedType.LPWStr)] out string? displayName);

        [PreserveSig]
        int GetAttributes(uint mask, out uint attributes);

        [PreserveSig]
        int Compare(IShellItem? other, uint hint, out int order);
    }

    /// <summary>IModalWindow's slot comes first because IFileDialog derives from it. The two
    /// trailing slots are IFileOpenDialog's own, kept so this vtable matches the object actually
    /// created; nothing above them shifts.</summary>
    [ComImport]
    [Guid(FileOpenDialogIid)]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileDialog
    {
        [PreserveSig]
        int Show(IntPtr owner);

        [PreserveSig]
        int SetFileTypes(uint count, IntPtr filterSpec);

        [PreserveSig]
        int SetFileTypeIndex(uint index);

        [PreserveSig]
        int GetFileTypeIndex(out uint index);

        [PreserveSig]
        int Advise(IntPtr sink, out uint cookie);

        [PreserveSig]
        int Unadvise(uint cookie);

        [PreserveSig]
        int SetOptions(uint options);

        [PreserveSig]
        int GetOptions(out uint options);

        [PreserveSig]
        int SetDefaultFolder(IShellItem folder);

        [PreserveSig]
        int SetFolder(IShellItem folder);

        [PreserveSig]
        int GetFolder(out IShellItem folder);

        [PreserveSig]
        int GetCurrentSelection(out IShellItem selection);

        [PreserveSig]
        int SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);

        [PreserveSig]
        int GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);

        [PreserveSig]
        int SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);

        [PreserveSig]
        int SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);

        [PreserveSig]
        int SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);

        [PreserveSig]
        int GetResult(out IShellItem result);

        [PreserveSig]
        int AddPlace(IShellItem folder, uint position);

        [PreserveSig]
        int SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string extension);

        [PreserveSig]
        int Close(int dialogResult);

        [PreserveSig]
        int SetClientGuid(in Guid guid);

        [PreserveSig]
        int ClearClientData();

        [PreserveSig]
        int SetFilter(IntPtr shellItem);

        [PreserveSig]
        int SetItemStates(IntPtr shellItemList, IntPtr itemStates, uint itemFlagsCount, int focus, uint shellItemAttributeFilters);

        [PreserveSig]
        int GetResults(out IntPtr shellItemList);
    }

    [DllImport("shell32.dll", EntryPoint = "SHCreateItemFromParsingName", CharSet = CharSet.Unicode)]
    private static extern int SHCreateItemFromParsingName(
        string path, IntPtr bindContext, in Guid riid, out IShellItem item);

    [DllImport("ole32.dll", EntryPoint = "CoCreateInstance", CharSet = CharSet.Unicode)]
    private static extern int CoCreateInstance(
        in Guid clsid, IntPtr outer, uint context, in Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object? result);
}
