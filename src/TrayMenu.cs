using System.Collections.Generic;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media.Animation;

// The menu of the icon near the clock. Built when it opens, so it always shows the current state.
partial class MainWindow
{
    const string MicIcon = "M10 2a3 3 0 0 1 3 3v4a3 3 0 0 1 -6 0V5a3 3 0 0 1 3 -3ZM4 9.500a6 6 0 0 0 12 0M10 15.500V18",
        ModelIcon = "M10 2 17 6v8l-7 4-7-4V6ZM3 6l7 4 7-4M10 10v8",
        SettingsIcon = "M3 6h7M14 6h3M3 14h3M10 14h7M12 4a2 2 0 1 0 .01 0ZM8 12a2 2 0 1 0 .01 0Z";
    // Kept in memory only, until the next dictation or the end of the application.
    string lastText = "";
    HwndSource? menuOwner;
    void OpenTrayMenu()
    {
        if (dark != DarkTheme) { dark = !dark; Paint(); }
        var sheet = TrayMenu();
        if (Motion) sheet.Opened += (_, _) => sheet.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)));
        // Windows closes a menu after a click elsewhere only if its application has the foreground. An invisible window takes it, so the main one stays where it is.
        // This must come first: a change of active window closes a menu that is already open.
        menuOwner ??= new HwndSource(0, 0, 0, 0, 0, "HandsFree menu", 0);
        Desktop.SetForegroundWindow(menuOwner.Handle);
        sheet.IsOpen = true;
    }
    ContextMenu TrayMenu()
    {
        var sheet = new ContextMenu { FontFamily = Sans, Placement = PlacementMode.MousePoint };
        MenuItem Add(ItemsControl into, string text, string? icon, Action? action, bool enabled = true)
        {
            var item = new MenuItem { Header = text, Icon = icon == null ? null : IconOf(icon, 20, 1.6), IsEnabled = enabled };
            if (action != null) item.Click += (_, _) => action();
            into.Items.Add(item); return item;
        }
        void Choices(string name, string icon, string current, IEnumerable<(string Name, bool On, Action Pick)> choices)
        {
            var item = Add(sheet, name, icon, null, !busy); item.InputGestureText = current;
            foreach (var (label, on, pick) in choices) { var choice = Add(item, label, on ? CheckMark : null, on ? null : pick); choice.IsChecked = on; }
        }
        var keys = string.Join(" + ", o.Shortcut.Split('+').Select(KeyName));
        bool setup = page == SetupPage;
        string state = setup ? T("Termine la configuration pour dicter.", "Finish the setup to dictate.")
            : recording != null ? T("Écoute en cours", "Listening")
            : hotkey == 0 ? T("Raccourci indisponible", "Shortcut unavailable")
            : (o.Mode == 1 ? T("Appuie sur ", "Press ") : T("Maintiens ", "Hold ")) + keys;
        var words = new StackPanel { Margin = new(12, 0, 0, 0), Children = { new TextBlock { Text = "HandsFree", FontWeight = FontWeights.SemiBold }, new TextBlock { Text = state, FontSize = 15, Foreground = Dim } } };
        var mark = Logo.Icon(34, Logo.Small); mark.Width = 20;
        var head = new MenuItem { Header = new StackPanel { Orientation = Orientation.Horizontal, Children = { mark, words } } };
        head.SetResourceReference(StyleProperty, "MenuHead"); AutomationProperties.SetName(head, "HandsFree, " + state);
        sheet.Items.Add(head);
        sheet.Items.Add(new Separator());
        if (ready && !setup) Add(sheet, T("Installer HandsFree ", "Install HandsFree ") + update!.Number, "M10 3v10M6 9.500 10 13.500 14 9.500M4 17h12", async () => await Install(), !busy).FontWeight = FontWeights.SemiBold;
        Add(sheet, T("Ouvrir HandsFree", "Open HandsFree"), "M3 4.500h14v11H3ZM3 8h14", Restore);
        if (!setup)
        {
            Add(sheet, T("Copier la dernière dictée", "Copy the last dictation"), "M7 7h9v10H7ZM13 4H4v10", () => Desktop.Copy(lastText), lastText != "");
            sheet.Items.Add(new Separator());
            Choices(T("Modèle", "Model"), ModelIcon, Active.Name, Model.All.Where(m => m.Installed).Select(m => (m.Name, m == Active, (Action)(() => Choose(m)))));
            try { microphones = Microphones(); } catch (NAudio.MmException) { microphones = []; }
            Choices("Microphone", MicIcon, o.MicName ?? T("Par défaut", "Default"), microphones.Prepend(null).Select(m => (m ?? T("Par défaut", "Default"), m == o.MicName, (Action)(() => UseMic(m)))));
            sheet.Items.Add(new Separator());
            if (!ready) Add(sheet, searching ? updateNote : T("Rechercher une mise à jour", "Check for updates"), "M16 10a6 6 0 1 1 -1.800 -4.300M16 3v4h-4", async () => await Search(true), !searching);
            Add(sheet, T("Réglages", "Settings"), SettingsIcon, () => { Navigate(2); Restore(); }, !busy);
        }
        Add(sheet, T("Quitter", "Quit"), "M10 3v7M6 5.500a6.500 6.500 0 1 0 8 0", Exit);
        return sheet;
    }
    void UseMic(string? name)
    {
        o.MicName = name; o.Microphone = Array.IndexOf(microphones, name) + 1; Save(); Refresh();
    }
    void CheckTrayMenu()
    {
        (int before, string text) = (page, lastText);
        foreach (int n in new[] { 0, SetupPage })
        {
            page = n; lastText = ""; var items = TrayMenu().Items.OfType<MenuItem>().ToArray();
            if (items.Length != (n == 0 ? 8 : 3) || items.Any(i => AutomationProperties.GetName(i) == "" && i.Header is not string { Length: > 0 })) throw new Exception("Tray menu " + n);
            if (n == 0 && (items[2].IsEnabled || items[3].Items.OfType<MenuItem>().Count(i => i.IsChecked) != 1)) throw new Exception("Tray menu state");
        }
        (page, lastText) = (before, text);
    }
}
