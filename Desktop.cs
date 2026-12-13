using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

static class Desktop
{
    [DllImport("user32")] public static extern nint GetForegroundWindow();
    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32")] static extern bool RegisterHotKey(nint window, int id, int mods, int key);
    [DllImport("user32")] public static extern bool UnregisterHotKey(nint window, int id);
    [DllImport("user32")] static extern uint SendInput(int count, Input[] inputs, int size);
    [DllImport("user32")] static extern uint GetClipboardSequenceNumber();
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
    public static async Task Insert(Target target, string text, bool paste, CancellationToken cancel)
    {
        for (int i = 0; i < 100 && new[] { 16, 17, 18, 91, 92 }.Any(Down); i++) await Task.Delay(20);
        cancel.ThrowIfCancellationRequested();
        if (new[] { 16, 17, 18, 91, 92 }.Any(Down) || Current() != target) throw new InvalidOperationException("Focus");
        if (!paste)
        {
            Send(target, text.SelectMany(c => new[] { new Input { type = 1, scan = c, flags = 4 }, new Input { type = 1, scan = c, flags = 6 } }).ToArray());
            return;
        }
        uint initial = GetClipboardSequenceNumber();
        var source = Clipboard.GetDataObject();
        var previous = new DataObject();
        var formats = source?.GetFormats(false) ?? [];
        foreach (var format in formats)
        {
            var value = source!.GetData(format, false) ?? throw new InvalidOperationException("Clipboard · " + format);
            previous.SetData(format, value, false);
        }
        var data = new DataObject();
        data.SetText(text);
        data.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[4]));
        data.SetData("CanUploadToCloudClipboard", new MemoryStream(new byte[4]));
        if (GetClipboardSequenceNumber() != initial) throw new InvalidOperationException("Clipboard");
        Clipboard.SetDataObject(data, false);
        uint stamp = GetClipboardSequenceNumber();
        try
        {
            Send(target, [new() { type = 1, key = 17 }, new() { type = 1, key = 86 }, new() { type = 1, key = 86, flags = 2 }, new() { type = 1, key = 17, flags = 2 }]);
            await Task.Delay(450);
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
