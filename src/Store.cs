using System.Runtime.InteropServices;
using Microsoft.Win32;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;

// The Microsoft Store copy: the Store signs and updates it, and Windows starts it through the startup task of its manifest.
static class Store
{
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern int GetCurrentPackageFullName(ref int length, char[]? name);
    // 15700 means the process has no package identity: the GitHub copy, a development build or a test.
    public static readonly bool Packaged = Identity();
    static bool Identity() { int length = 0; return GetCurrentPackageFullName(ref length, null) != 15700; }
    const string Task = "HandsFree";
    const string GitHubKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\Nexko.HandsFree";

    public static string Data => Windows.Storage.ApplicationData.Current.LocalFolder.Path;
    public static bool StartedWithWindows => Packaged && AppInstance.GetActivatedEventArgs()?.Kind == ActivationKind.StartupTask;
    // The user can also turn it off in Settings or the Task Manager; then only they can turn it back on.
    public static bool Starts => State() is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
    public static bool Start(bool on)
    {
        var task = StartupTask.GetAsync(Task).AsTask().GetAwaiter().GetResult();
        if (!on) { task.Disable(); return true; }
        return task.RequestEnableAsync().AsTask().GetAwaiter().GetResult() is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
    }
    static StartupTaskState State() => StartupTask.GetAsync(Task).AsTask().GetAwaiter().GetResult().State;
    // Both copies would fight over the same shortcut.
    public static bool GitHubCopy => Packaged && Registry.GetValue(GitHubKey, "UninstallString", null) is string;

    public static void Check()
    {
        if (Packaged) throw new InvalidOperationException("Store");
        if (StartedWithWindows || GitHubCopy) throw new InvalidOperationException("Store");
        Console.WriteLine("Store OK");
    }
}
