// The Windows windows for choosing files or a folder. They run on a thread of their own, so that the world keeps
// moving behind them.
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace MindSim;

static unsafe class FileDialog
{
    [StructLayout(LayoutKind.Sequential)]
    struct OpenFileName
    {
        public int Size;
        public IntPtr Owner, Instance, Filter, CustomFilter;
        public int MaxCustomFilter, FilterIndex;
        public IntPtr File;
        public int MaxFile;
        public IntPtr FileTitle;
        public int MaxFileTitle;
        public IntPtr InitialDir, Title;
        public int Flags;
        public short FileOffset, FileExtension;
        public IntPtr DefExt, CustData, Hook, TemplateName, Reserved;
        public int Reserved2, FlagsEx;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BrowseInfo
    {
        public IntPtr Owner, Root, DisplayName, Title;
        public int Flags;
        public IntPtr Callback, Param;
        public int Image;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetOpenFileNameW")]
    static extern bool GetOpenFileName(ref OpenFileName open);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHBrowseForFolderW")]
    static extern IntPtr BrowseForFolder(ref BrowseInfo info);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetPathFromIDListW")]
    static extern bool PathFromList(IntPtr list, IntPtr path);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
    static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wide, IntPtr text);
    [DllImport("ole32.dll")]
    static extern void CoTaskMemFree(IntPtr memory);

    public static bool Possible => OperatingSystem.IsWindows();

    static Task<string[]> OnItsOwnThread(Func<string[]> ask)
    {
        var answer = new TaskCompletionSource<string[]>();
        var thread = new Thread(() =>
        {
            try { answer.SetResult(ask()); }
            catch (Exception e) { Console.WriteLine($"file window: {e.Message}"); answer.SetResult(Array.Empty<string>()); }
        }) { IsBackground = true };
        if (OperatingSystem.IsWindows()) thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return answer.Task;
    }

    /// <summary>One or several songs.</summary>
    /// <param name="from">The folder the window opens in (empty: where Windows likes).</param>
    public static Task<string[]> Files(IntPtr owner, string title, string kind, string from) => OnItsOwnThread(() =>
    {
        const int Room = 1 << 16;
        const int Explorer = 0x80000, Several = 0x200, MustExist = 0x1000, KeepFolder = 0x8, HideReadOnly = 0x4;
        IntPtr file = Marshal.AllocHGlobal(Room * 2), filter = Marshal.StringToHGlobalUni(kind + " (mp3, flac, wav, ogg)\0*.mp3;*.flac;*.wav;*.ogg\0"),
            head = Marshal.StringToHGlobalUni(title), start = Begin(from);
        try
        {
            new Span<char>((void*)file, Room).Clear();
            var open = new OpenFileName
            {
                Size = sizeof(OpenFileName), Owner = owner, Filter = filter, FilterIndex = 1, File = file, MaxFile = Room, Title = head, InitialDir = start,
                Flags = Explorer | Several | MustExist | KeepFolder | HideReadOnly,
            };
            if (!GetOpenFileName(ref open)) return Array.Empty<string>();
            // Either one whole path, or the folder and then the names, each ended by a zero, and a second zero at the end.
            var all = new Span<char>((void*)file, Room);
            var parts = new List<string>();
            for (int at = 0; at < Room && all[at] != 0;)
            {
                int length = all[at..].IndexOf('\0');
                parts.Add(new string(all.Slice(at, length)));
                at += length + 1;
            }
            return parts.Count <= 1 ? parts.ToArray() : parts.Skip(1).Select(name => Path.Combine(parts[0], name)).Order(StringComparer.CurrentCultureIgnoreCase).ToArray();
        }
        finally { Marshal.FreeHGlobal(file); Marshal.FreeHGlobal(filter); Marshal.FreeHGlobal(head); Marshal.FreeHGlobal(start); }
    });

    /// <summary>The folder to begin with as text for Windows; none if it is not there (this may wait for a sleeping disk, so only here).</summary>
    static IntPtr Begin(string from) => from.Length > 0 && Directory.Exists(from) ? Marshal.StringToHGlobalUni(from) : IntPtr.Zero;

    /// <summary>Windows asks this when the folder window has opened: it goes to the folder given along.</summary>
    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    static int FolderOpened(IntPtr window, uint message, IntPtr _, IntPtr start)
    {
        const uint Initialized = 1, SetSelection = 0x400 + 103;
        if (message == Initialized && start != IntPtr.Zero) SendMessage(window, SetSelection, 1, start);
        return 0;
    }

    public static Task<string[]> Folder(IntPtr owner, string title, string from) => OnItsOwnThread(() =>
    {
        const int OnlyFolders = 0x1, NewStyle = 0x40, NoNewFolder = 0x200;
        IntPtr head = Marshal.StringToHGlobalUni(title), name = Marshal.AllocHGlobal(1024), path = Marshal.AllocHGlobal(1024), start = Begin(from);
        try
        {
            var info = new BrowseInfo { Owner = owner, DisplayName = name, Title = head, Flags = OnlyFolders | NewStyle | NoNewFolder,
                Callback = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, int>)&FolderOpened, Param = start };
            var list = BrowseForFolder(ref info);
            if (list == IntPtr.Zero) return Array.Empty<string>();
            bool read = PathFromList(list, path);
            CoTaskMemFree(list);
            return read ? new[] { Marshal.PtrToStringUni(path)! } : Array.Empty<string>();
        }
        finally { Marshal.FreeHGlobal(head); Marshal.FreeHGlobal(name); Marshal.FreeHGlobal(path); Marshal.FreeHGlobal(start); }
    });
}
