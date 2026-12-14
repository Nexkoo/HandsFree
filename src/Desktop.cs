using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

// Fast types the beginning, then pastes what is left so the whole text appears within the chosen time.
enum Insertion { Fast, Paste, Type }

static class Desktop
{
    [DllImport("user32")] public static extern nint GetForegroundWindow();
    [DllImport("user32")] public static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32")] static extern bool RegisterHotKey(nint window, int id, int mods, int key);
    [DllImport("user32")] public static extern bool UnregisterHotKey(nint window, int id);
    [DllImport("user32")] static extern uint SendInput(int count, Input[] inputs, int size);
    [DllImport("user32")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] static extern nint GetStyle(nint window, int index);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] static extern nint SetStyle(nint window, int index, nint value);
    [DllImport("user32")] static extern bool SetWindowDisplayAffinity(nint window, uint affinity);
    [StructLayout(LayoutKind.Sequential)] struct AppBar { public int Size; public nint Window; public int Message, Edge, Left, Top, Right, Bottom; public nint Param; }
    [DllImport("user32")] static extern bool GetWindowRect(nint window, out System.Drawing.Rectangle edges);
    public static System.Windows.Thickness Overflow(nint window, double scale)
    {
        // The last two fields hold the right and bottom edges here, not a size.
        GetWindowRect(window, out var w); var screen = System.Windows.Forms.Screen.FromHandle(window).WorkingArea;
        double Out(int pixels) => Math.Max(0, pixels) / scale;
        return new(Out(screen.Left - w.X), Out(screen.Top - w.Y), Out(w.Width - screen.Right), Out(w.Height - screen.Bottom));
    }
    [DllImport("shell32")] static extern nint SHAppBarMessage(int message, ref AppBar data);
    public static bool HiddenTaskbar { get { var data = new AppBar { Size = Marshal.SizeOf<AppBar>() }; return (SHAppBarMessage(4, ref data) & 1) != 0; } }
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
    // Rounded corners and a border that follows the theme, as for any Windows 11 window.
    public static void Frame(nint window, bool dark)
    {
        int on = dark ? 1 : 0, round = 2;
        DwmSetWindowAttribute(window, 20, ref on, sizeof(int)); DwmSetWindowAttribute(window, 33, ref round, sizeof(int));
    }
    public static void NeverActivate(nint window) => SetStyle(window, -20, GetStyle(window, -20) | 0x08000000);
    public static bool HideFromCapture(nint window, bool hide) => SetWindowDisplayAffinity(window, hide ? 0x11u : 0);
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Input
    {
        [FieldOffset(0)] public int type;
        [FieldOffset(8)] public ushort key;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public int flags;
    }
    [DllImport("user32")] static extern bool GetGUIThreadInfo(uint thread, ref GuiInfo info);
    [StructLayout(LayoutKind.Sequential)]
    struct GuiInfo
    {
        public int size, flags;
        public nint active, focus, capture, menu, move, caret;
        public int left, top, right, bottom;
    }
    internal record struct Target(nint Window, nint Field);
    internal static Target Current()
    {
        var info = new GuiInfo { size = Marshal.SizeOf<GuiInfo>() };
        return GetGUIThreadInfo(0, ref info) ? new(info.active, info.focus) : new(GetForegroundWindow(), 0);
    }
    public static bool Down(int key) => GetAsyncKeyState(key) < 0;
    public static int Bind(nint window, string shortcut)
    {
        UnregisterHotKey(window, 1);
        try
        {
            var gesture = (KeyGesture)new KeyGestureConverter().ConvertFromInvariantString(shortcut)!;
            int vk = KeyInterop.VirtualKeyFromKey(gesture.Key);
            if (vk > 0 && RegisterHotKey(window, 1, (int)gesture.Modifiers | 0x4000, vk)) return vk;
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or FormatException) { }
        return 0;
    }
    public static bool Escape(nint window) => RegisterHotKey(window, 2, 0x4000, 27);
    static void Send(Target target, Input[] keys)
    {
        if (target.Window == 0 || Current() != target || SendInput(keys.Length, keys, 40) != keys.Length)
            throw new InvalidOperationException("Insertion / focus");
    }
    public static bool Submit(Target target, bool ctrl)
    {
        var enter = new Input[] { new() { type = 1, key = 13 }, new() { type = 1, key = 13, flags = 2 } };
        try { Send(target, ctrl ? [new() { type = 1, key = 17 }, .. enter, new() { type = 1, key = 17, flags = 2 }] : enter); return true; }
        catch (InvalidOperationException) { return false; }
    }
    static DataObject Private(string text)
    {
        var data = new DataObject();
        data.SetText(text);
        data.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[4]));
        data.SetData("CanUploadToCloudClipboard", new MemoryStream(new byte[4]));
        return data;
    }
    public static bool Copy(string text)
    {
        try { Clipboard.SetDataObject(Private(text), true); return true; }
        catch (ExternalException) { return false; }
    }
    // How many characters are typed before the rest is pasted, and over how many ms.
    static (int Head, int Span) Plan(string text, int limit)
    {
        // The app still needs time to show the text, and handles typed characters one by one, so only a part can be typed in time.
        int room = Math.Max(40, limit - 180), typed = room * 60 / 220;
        int head = text.Length <= typed * 2 ? text.Length : text.LastIndexOf(' ', typed) + 1;
        // A few words do not need three seconds.
        return (head, Math.Min(room, Math.Max(220, head * 30)));
    }
    public static void Check()
    {
        string words = string.Concat(Enumerable.Repeat("mot ", 1000));
        if (Plan("Bonjour", 400) != (7, 220) || Plan(words, 400) != (60, 220) || Plan("Bonjour", 3000) != (7, 220) || Plan(words, 3000) is not { Head: > 700 and < 800, Span: 2820 } || Plan(words, 100).Span != 40 || Plan(new string('a', 500), 400).Head != 0)
            throw new Exception("Writing time");
    }
    public static async Task Insert(Target target, string text, Insertion mode, int limit, CancellationToken cancel)
    {
        // Ten seconds: the keys may still be held by someone who believes they have to be.
        for (int i = 0; i < 500 && !cancel.IsCancellationRequested && new[] { 16, 17, 18, 91, 92 }.Any(Down); i++) await Task.Delay(20);
        cancel.ThrowIfCancellationRequested();
        if (new[] { 16, 17, 18, 91, 92 }.Any(Down) || Current() != target) throw new InvalidOperationException("Focus");
        void Type(string part) => Send(target, part.SelectMany(c => new[] { new Input { type = 1, scan = c, flags = 4 }, new Input { type = 1, scan = c, flags = 6 } }).ToArray());
        if (mode == Insertion.Type) { Type(text); return; }
        var (head, span) = mode == Insertion.Paste ? (0, 0) : Plan(text, limit);
        if (head > 0) await TypeOver(text[..head]);
        if (head == text.Length) return;
        async Task TypeOver(string part)
        {
            var clock = Stopwatch.StartNew();
            for (int sent = 0; sent < part.Length;)
            {
                int next = Math.Clamp((int)(part.Length * (clock.ElapsedMilliseconds + 20) / span), sent + 1, part.Length);
                if (next < part.Length && char.IsLowSurrogate(part[next])) next++;
                Type(part[sent..next]); sent = next;
                if (sent < part.Length) await Task.Delay(10, cancel);
            }
        }
        var previous = new DataObject(); string[] formats = [];
        // Read after the typed part, which can last: something copied meanwhile must come back too.
        try
        {
            uint initial = GetClipboardSequenceNumber();
            var source = Clipboard.GetDataObject(); formats = source?.GetFormats(false) ?? [];
            foreach (var format in formats)
            {
                var value = source!.GetData(format, false) ?? throw new InvalidOperationException("Clipboard · " + format);
                previous.SetData(format, value, false);
            }
            if (GetClipboardSequenceNumber() != initial) throw new InvalidOperationException("Clipboard");
        }
        // Content that cannot be restored must not be lost. Typing is slower but safe.
        catch (Exception) when (mode == Insertion.Fast) { Type(text[head..]); return; }
        Clipboard.SetDataObject(Private(text[head..]), false);
        uint stamp = GetClipboardSequenceNumber();
        try
        {
            Send(target, [new() { type = 1, key = 17 }, new() { type = 1, key = 86 }, new() { type = 1, key = 86, flags = 2 }, new() { type = 1, key = 17, flags = 2 }]);
            // The app reads the clipboard only after the typed part. Restoring too early would paste the old content.
            await Task.Delay(head > 0 ? 900 : 450);
        }
        finally
        {
            if (GetClipboardSequenceNumber() == stamp)
            {
                if (formats.Length == 0) Clipboard.Clear(); else Clipboard.SetDataObject(previous, true);
            }
        }
    }
}
