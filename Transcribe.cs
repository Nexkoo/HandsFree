using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

// Binding to transcribe.cpp 0.6.0, loaded from the "transcribe" folder. Only the worker process uses it.
sealed class Transcriber : IDisposable
{
    const string Lib = "transcribe";
    const int Cpu = 1, Vulkan = 3, Truncated = 18, Repetition = 19, VocabularyFeature = 7, Segments = 2;
    [StructLayout(LayoutKind.Sequential)] struct Init { public ulong Size; public nint Folder; public uint Allowed; }
    [StructLayout(LayoutKind.Sequential)] struct Load { public ulong Size; public int Backend; public nint Device; public byte NoMap, HeaderOnly; }
    [StructLayout(LayoutKind.Sequential)] struct Session { public ulong Size; public int Threads, Cache, Context; }
    [StructLayout(LayoutKind.Sequential)]
    struct Params
    {
        public ulong Size; public int Task, Timestamps, Punctuation, Numbers, Speakers;
        public nint Language, Target; public byte KeepTags; public nint Family; public int Drafts;
        public nint Vocabulary; public int VocabularyCount; public nint Prompt, Prefix; public int Style;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct DeviceInfo
    {
        public ulong Size; public nint Name, Description, Kind, Id; public ulong Total, Free; public int Type; public nint Uuid;
    }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Log(int level, nint message, nint user);

    [DllImport(Lib)] static extern nuint transcribe_abi_struct_size(int which);
    [DllImport(Lib)] static extern void transcribe_log_set(Log callback, nint user);
    [DllImport(Lib)] static extern nint transcribe_status_string(int status);
    [DllImport(Lib)] static extern void transcribe_backend_init_params_init(ref Init value);
    [DllImport(Lib)] static extern int transcribe_init_backends_ex(ref Init value);
    [DllImport(Lib)] static extern int transcribe_device_count();
    [DllImport(Lib)] static extern nint transcribe_device_get(int index);
    [DllImport(Lib)] static extern void transcribe_device_info_init(ref DeviceInfo value);
    [DllImport(Lib)] static extern int transcribe_device_get_info(nint device, ref DeviceInfo value);
    [DllImport(Lib)] static extern void transcribe_model_load_params_init(ref Load value);
    [DllImport(Lib)] static extern void transcribe_session_params_init(ref Session value);
    [DllImport(Lib)] static extern void transcribe_run_params_init(ref Params value);
    [DllImport(Lib)] static extern int transcribe_open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, ref Load load, ref Session session, out nint handle);
    [DllImport(Lib)] static extern void transcribe_close(nint session);
    [DllImport(Lib)] static extern nint transcribe_get_model(nint session);
    [DllImport(Lib)][return: MarshalAs(UnmanagedType.I1)] static extern bool transcribe_model_supports(nint model, int feature);
    [DllImport(Lib)] static extern int transcribe_run(nint session, float[] pcm, int samples, ref Params value);
    [DllImport(Lib)] static extern int transcribe_stream_begin(nint session, ref Params value, nint stream);
    [DllImport(Lib)] static extern int transcribe_stream_feed(nint session, float[] pcm, int samples, nint update);
    [DllImport(Lib)] static extern int transcribe_stream_finalize(nint session, nint update);
    [DllImport(Lib)] static extern void transcribe_stream_reset(nint session);
    [DllImport(Lib)] static extern nint transcribe_full_text(nint session);
    [DllImport(Lib)] static extern nint transcribe_detected_language(nint session);

    // Messages may contain recognized text, so they are dropped.
    static readonly Log Silent = (_, _, _) => { };
    readonly nint session;
    readonly bool vocabulary, timed;

    static Transcriber() => NativeLibrary.SetDllImportResolver(Assembly.GetExecutingAssembly(), (name, _, _) =>
        name == Lib ? NativeLibrary.Load(Path.Combine(AppContext.BaseDirectory, "transcribe", "transcribe.dll")) : 0);
    static void Ensure(int status)
    {
        if (status != 0) throw new InvalidOperationException("transcribe.cpp · " + Marshal.PtrToStringUTF8(transcribe_status_string(status)));
    }

    // `device` counts Vulkan cards. A negative value selects the CPU and never loads the graphics driver.
    public Transcriber(string path, int device, bool timed)
    {
        this.timed = timed;
        transcribe_log_set(Silent, 0);
        foreach (var (id, size) in new[] { (0, Marshal.SizeOf<Load>()), (1, Marshal.SizeOf<Session>()), (2, Marshal.SizeOf<Params>()), (13, Marshal.SizeOf<DeviceInfo>()), (15, Marshal.SizeOf<Init>()) })
            if ((int)transcribe_abi_struct_size(id) != size) throw new InvalidOperationException("transcribe.cpp ABI " + id);
        var init = new Init(); transcribe_backend_init_params_init(ref init);
        init.Allowed = device < 0 ? 1u : 5u;
        Ensure(transcribe_init_backends_ex(ref init));
        var load = new Load(); transcribe_model_load_params_init(ref load);
        load.Backend = device < 0 ? Cpu : Vulkan;
        if (device >= 0) load.Device = Card(device);
        var options = new Session(); transcribe_session_params_init(ref options);
        options.Threads = Math.Clamp(Environment.ProcessorCount / 2, 1, 8);
        Ensure(transcribe_open(path, ref load, ref options, out session));
        vocabulary = transcribe_model_supports(transcribe_get_model(session), VocabularyFeature);
    }
    static nint Card(int index)
    {
        for (int i = 0; i < transcribe_device_count(); i++)
        {
            var info = new DeviceInfo(); transcribe_device_info_init(ref info);
            nint device = transcribe_device_get(i);
            Ensure(transcribe_device_get_info(device, ref info));
            if (Marshal.PtrToStringUTF8(info.Kind) == "vulkan" && index-- == 0) return device;
        }
        throw new InvalidOperationException("Vulkan");
    }
    // Some models write "word , word".
    string Text => Regex.Replace(Marshal.PtrToStringUTF8(transcribe_full_text(session)) ?? "", @"(?<=[\p{L}\d]) +([,.])(?=\s|$)", "$1").Trim();
    public string? Language => Marshal.PtrToStringUTF8(transcribe_detected_language(session)) is { Length: > 0 } found ? found : null;

    int With(string? language, string[] words, Func<Params, int> call)
    {
        var value = new Params(); transcribe_run_params_init(ref value);
        // Whisper needs them to move between 30 s windows. Without them it drops the sentence on the border.
        value.Timestamps = timed ? Segments : 0;
        var held = new System.Collections.Generic.List<nint>();
        nint Hold(string text) { nint copy = Marshal.StringToCoTaskMemUTF8(text); held.Add(copy); return copy; }
        nint list = 0;
        try
        {
            if (language != null) value.Language = Hold(language);
            if (vocabulary && words.Length > 0)
            {
                list = Marshal.AllocHGlobal(words.Length * nint.Size);
                Marshal.Copy(words.Select(Hold).ToArray(), 0, list, words.Length);
                value.Vocabulary = list; value.VocabularyCount = words.Length;
            }
            return call(value);
        }
        finally
        {
            foreach (nint copy in held) Marshal.FreeCoTaskMem(copy);
            Marshal.FreeHGlobal(list);
        }
    }
    public string Run(float[] pcm, string? language, string[] words)
    {
        int status = With(language, words, value => transcribe_run(session, pcm, pcm.Length, ref value));
        // Both keep a usable partial text, which is better than losing the dictation.
        if (status is not (Truncated or Repetition)) Ensure(status);
        return Text;
    }
    public string Stream(float[] pcm, string? language, bool first, bool last)
    {
        if (first)
        {
            transcribe_stream_reset(session);
            Ensure(With(language, [], value => transcribe_stream_begin(session, ref value, 0)));
        }
        if (pcm.Length > 0) Ensure(transcribe_stream_feed(session, pcm, pcm.Length, 0));
        if (last) Ensure(transcribe_stream_finalize(session, 0));
        return Text;
    }
    public void Dispose() => transcribe_close(session);
}
