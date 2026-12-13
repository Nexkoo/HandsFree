global using System;
global using System.IO;
global using System.Linq;
global using System.Threading.Tasks;
global using System.Diagnostics;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Shell;
using Microsoft.Win32;
[assembly: AssemblyTitle("HandsFree"), AssemblyProduct("HandsFree"), AssemblyCompany("Nexko")]

// The window of the installation and of the removal. It only runs the silent NSIS setup and shows how far it is.
// build.ps1 compiles it for the .NET Framework included in Windows 11, so it opens before anything is installed.
sealed class Install : Window
{
    const double Low = 292;
    static readonly bool english = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "fr";
    static string T(string fr, string en) => english ? en : fr;
    readonly Logo logo;
    readonly Scene scene = new("", "") { Margin = new(36, 0, 44, 0) };
    readonly Grid foot = new() { Margin = new(36, 0, 44, 22), VerticalAlignment = VerticalAlignment.Bottom };
    readonly Button shut = new() { Content = Look.IconOf("M0 0 10 10M10 0 0 10", 10, 1) };
    // The setup or uninstaller, the folder of HandsFree, then the size and the number of this version.
    readonly string program, folder, version;
    readonly long total;
    bool working;

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            var app = new Application();
            using (var styles = File.OpenRead(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Buttons.xaml"))) app.Resources.MergedDictionaries.Add((ResourceDictionary)System.Windows.Markup.XamlReader.Load(styles));
            Look.UseColors(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0);
            bool remove = args.Length == 3 && args[0] == "/remove";
            if (!remove && args.Length != 4) return 2;
            app.Run(remove ? new Install(args[1], args[2], 0, "") : new Install(args[0], args[1], long.Parse(args[2], CultureInfo.InvariantCulture), args[3]));
            return 0;
        }
        // NSIS then shows its own pages.
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
    Install(string program, string folder, long total, string version)
    {
        (this.program, this.folder, this.total, this.version) = (program, folder, total, version);
        bool remove = total == 0;
        Title = "HandsFree"; Width = 1060; Height = Look.Tall; ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = Look.Sans; FontSize = 17; UseLayoutRounding = true; Background = Look.Tone("Bg"); Foreground = Look.Tone("Fg");
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 36, GlassFrameThickness = new(0, 0, 0, 1), ResizeBorderThickness = new(0), CornerRadius = new(0), UseAeroCaptionButtons = false });
        SourceInitialized += (_, _) =>
        {
            int on = Background == Brushes.White || ((SolidColorBrush)Background).Color.R > 128 ? 0 : 1, round = 2; var window = new WindowInteropHelper(this).Handle;
            DwmSetWindowAttribute(window, 20, ref on, sizeof(int)); DwmSetWindowAttribute(window, 33, ref round, sizeof(int));
        };
        Closing += (_, e) => e.Cancel = working;
        logo = new Logo(Foreground, Background, true) { Height = Math.Max(120, Height - 36 - Low) };
        var shrink = Look.Styled(new Button { Content = Look.IconOf("M0 5H10", 10, 1) }, "Caption", () => WindowState = WindowState.Minimized);
        System.Windows.Automation.AutomationProperties.SetName(shrink, T("Réduire", "Minimize")); System.Windows.Automation.AutomationProperties.SetName(shut, T("Fermer", "Close"));
        Content = new Grid { Children = { new StackPanel { Children = { new Grid { Children = { Look.Brand(), new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { shrink, Look.Styled(shut, "Close", Close) } } } }, logo, scene } }, foot } };
        if (remove) Leave(); else Welcome();
        Loaded += (_, _) => scene.Appear();
    }
    void Foot(string left, string right)
    {
        foot.Children.Clear();
        foreach (var (text, side) in new[] { (left, HorizontalAlignment.Left), (right, HorizontalAlignment.Right) }) foot.Children.Add(new TextBlock { Text = text, FontSize = 16, Foreground = Look.Tone("Dim"), HorizontalAlignment = side });
    }
    void Work(bool on) { working = on; shut.IsEnabled = !on; shut.Opacity = on ? .3 : 1; }

    void Welcome()
    {
        logo.Rest = 0;
        bool again = File.Exists(Path.Combine(folder, "HandsFree.exe"));
        scene.Say(T("Parle. Le texte s’écrit.", "Speak. The text appears."), T("La dictée pour toutes tes applications Windows.", "Dictation for all your Windows apps."), Look.BigButton(again ? T("Mettre à jour", "Update") : T("Installer", "Install"), async () => await Put()));
        Foot(T("Sans compte. Ta voix reste sur ce PC.", "No account. Your voice stays on this PC."), "Version " + version);
    }
    // The logo is drawn while the files are written: its stroke is the progress bar.
    async Task Put()
    {
        long missing = total + (200L << 20) - new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace;
        if (missing > 0 && !File.Exists(Path.Combine(folder, "HandsFree.exe"))) { Stopped(T($"Il manque {(missing >> 20) + 1} Mio sur le disque. Libère de la place, puis réessaie.", $"The disk is {(missing >> 20) + 1} MiB short. Free some space, then try again.")); return; }
        Work(true); Foot("", ""); scene.Say(T("On prépare tout.", "Setting things up."), "0 %"); scene.Appear();
        try
        {
            // NSIS wants the folder last, without quotes.
            using var setup = Process.Start(new ProcessStartInfo(program, "/S /D=" + folder) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() })!;
            await Look.Run(650, p => logo.Rest = p);
            logo.Drawn = logo.Filled = logo.Voice = logo.Aim = 0; logo.Rest = null;
            double shown = 0;
            await Look.Frames(past =>
            {
                bool over = setup.HasExited; if (over && setup.ExitCode != 0) return false;
                double real = over ? 1 : Math.Min(.99, GetProcessIoCounters(setup.Handle, out var done) ? done.Written / (double)total : 0);
                // Files come in bursts. The hand moves evenly, and never draws itself in less than two seconds.
                shown = Math.Min(real, shown + Math.Min((real - shown) * (1 - Math.Exp(-past / 250)) + past / 20000, past / 2000));
                logo.Drawn = shown; logo.InvalidateVisual(); scene.Text = Math.Floor(shown * 100).ToString("0") + " %";
                return shown < 1;
            });
            if (setup.ExitCode != 0 || !File.Exists(Path.Combine(folder, "HandsFree.exe"))) { Stopped(T("HandsFree est peut-être encore ouvert. Quitte-le depuis son icône près de l’horloge, puis réessaie.", "HandsFree may still be open. Quit it from its icon near the clock, then try again.")); return; }
            await Look.Run(420, p => { logo.Filled = p; logo.InvalidateVisual(); });
            logo.Aim = 1; await Task.Delay(Look.Motion ? 700 : 0);
            await Open(); Work(false); Close();
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException) { Stopped(e.Message); }
    }
    // HandsFree opens over this window, which leaves only once it is covered.
    async Task Open()
    {
        using var app = Process.Start(new ProcessStartInfo(Path.Combine(folder, "HandsFree.exe"), FormattableString.Invariant($"--at={Left:0},{Top:0}")) { UseShellExecute = false, WorkingDirectory = folder })!;
        for (int wait = 0, found = 0; wait < 300 && found < 20 && !app.HasExited; wait++)
        {
            var window = FindWindow(null, Look.WindowTitle);
            // It may be set to start hidden.
            if (window != IntPtr.Zero) found++;
            if (IsWindowVisible(window)) { await Task.Delay(400); return; }
            await Task.Delay(100);
        }
    }
    void Stopped(string reason)
    {
        Work(false); logo.Rest = 0; logo.Drawn = logo.Filled = 0; Foot("", "");
        scene.Say(T("L’installation s’est arrêtée.", "The installation stopped."), reason, Look.BigButton(T("Réessayer", "Try again"), async () => await Put()), Look.LinkOf(T("Fermer", "Close"), Close)); scene.Appear();
    }

    void Leave()
    {
        string data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HandsFree"), models = Path.Combine(data, "models");
        long size = Directory.Exists(models) ? new DirectoryInfo(models).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;
        var list = new StackPanel { Width = 640, HorizontalAlignment = HorizontalAlignment.Left };
        CheckBox? Choice(bool any, string text, string hint)
        {
            if (!any) return null;
            var words = new StackPanel { Children = { new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap } } };
            if (hint != "") words.Children.Add(new TextBlock { Text = hint, FontSize = 15, Foreground = Look.Tone("Dim") });
            var box = new CheckBox { Content = words, MinHeight = 44, Margin = new(0, 0, 0, 5) }; System.Windows.Automation.AutomationProperties.SetName(box, text);
            list.Children.Add(box); return box;
        }
        var all = Choice(size > 0, T("Effacer les modèles téléchargés", "Delete the downloaded models"), size < 1 << 30 ? $"{size >> 20} " + T("Mio", "MiB") : (size / 1073741824d).ToString("0.0", CultureInfo.CurrentUICulture) + T(" Gio", " GiB"));
        var mine = Choice(File.Exists(Path.Combine(data, "config.json")) || File.Exists(Path.Combine(data, "history.json")), T("Effacer mes réglages, mon dictionnaire et mon historique", "Delete my settings, dictionary and history"), "");
        scene.Say(T("Désinstaller HandsFree ?", "Uninstall HandsFree?"), list.Children.Count == 0 ? T("Tu pourras le réinstaller quand tu veux.", "You can install it again at any time.") : T("Tes réglages et tes modèles restent sur ce PC, sauf si tu choisis de les effacer.", "Your settings and models stay on this PC unless you choose to delete them."),
            Look.BigButton(T("Désinstaller", "Uninstall"), async () => await Remove(all?.IsChecked == true, mine?.IsChecked == true)), Look.LinkOf(T("Annuler", "Cancel"), Close));
        if (list.Children.Count > 0) scene.Add(list, 22);
    }
    async Task Remove(bool models, bool settings)
    {
        Work(true); while (scene.Children.Count > 1) scene.Children.RemoveAt(1);
        scene.Say(T("On range tout.", "Tidying up."), T("Encore quelques secondes.", "A few more seconds."));
        int code = 1; string copy = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Uninstall.exe");
        try
        {
            // From a copy, the uninstaller can be waited for and can also delete itself.
            File.Copy(program, copy, true);
            using var setup = Process.Start(new ProcessStartInfo(copy, "/S" + (models ? " /MODELS" : "") + (settings ? " /SETTINGS" : "") + " _?=" + folder) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() })!;
            await Task.Run(() => setup.WaitForExit()); code = setup.ExitCode;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException) { }
        Work(false);
        if (code != 0 || File.Exists(Path.Combine(folder, "HandsFree.exe")))
        {
            scene.Say(T("HandsFree est encore là.", "HandsFree is still here."), T("Quitte-le depuis son icône près de l’horloge, puis réessaie.", "Quit it from its icon near the clock, then try again."), Look.BigButton(T("Réessayer", "Try again"), async () => await Remove(models, settings)), Look.LinkOf(T("Fermer", "Close"), Close));
            return;
        }
        scene.Say(T("À bientôt.", "See you."), T("HandsFree est désinstallé.", "HandsFree is uninstalled."), Look.BigButton(T("Fermer", "Close"), Close, true)); scene.Appear();
        // The stroke goes back the way it came.
        await Look.Run(300, p => { logo.Filled = 1 - p; logo.InvalidateVisual(); });
        await Look.Run(1500, p => { logo.Drawn = 1 - p; logo.InvalidateVisual(); });
        await Look.Run(650, p => logo.Rest = 1 - p);
    }

    [StructLayout(LayoutKind.Sequential)] struct Counters { public ulong Reads, Writes, Others, Read, Written, Other; }
    [DllImport("kernel32")] static extern bool GetProcessIoCounters(IntPtr process, out Counters counters);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string? cls, string title);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
