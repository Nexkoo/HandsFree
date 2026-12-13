using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using System.Windows.Shell;

// Colors, type and the few controls every page is made of. Their styles are in Buttons.xaml.
partial class MainWindow
{
    static readonly Uri pack = new("pack://application:,,,/");
    static readonly FontFamily Sans = new(pack, "./fonts/#Source Sans 3, Segoe UI"), Serif = new(pack, "./fonts/#Literata 36pt, Georgia");
    static readonly Brush Night = ColorOf("#141516"), Listening = ColorOf("#FF5A48");
    bool dark;
    Brush Fg = Brushes.Black, Bg = Brushes.White, Soft = Brushes.White, Dim = Brushes.Gray, Rule = Brushes.Gray, Alert = Brushes.Red;
    static bool Motion => SystemParameters.ClientAreaAnimation;
    static SolidColorBrush ColorOf(string hex) { var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); brush.Freeze(); return brush; }

    void Paint()
    {
        Brush Set(string name, string light, string night) { var brush = ColorOf(dark ? night : light); Application.Current.Resources[name] = brush; return brush; }
        Fg = Set("Fg", "#141516", "#F3F3F1"); Bg = Set("Bg", "#FFFFFF", "#151617");
        Soft = Set("Soft", "#F3F3F2", "#1E2021"); Dim = Set("Dim", "#5A5E60", "#ADB2B4"); Rule = Set("Rule", "#DCDEDD", "#383B3D");
        Set("Off", "#85898B", "#73787A"); Set("Focus", "#2A6DF0", "#7FAEFF"); Alert = Set("Alert", "#B3261E", "#FFB4AB");
        Background = Bg; Foreground = Fg;
        if (handle != 0) Desktop.Frame(handle, dark);
    }

    static Path IconOf(string data, double size = 20, double width = 1.7)
    {
        var icon = new Path { Data = Geometry.Parse(data), Width = size, Height = size, StrokeThickness = width, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center };
        icon.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding { Path = new("(0)", System.Windows.Documents.TextElement.ForegroundProperty), RelativeSource = System.Windows.Data.RelativeSource.Self });
        return icon;
    }
    const string CheckMark = "M4 10.5 8 14.5 16 5.5", Arrow = "M5 8 10 13 15 8";

    static Button ButtonOf(string text, Action action, bool quiet = false) => Styled(new Button { Content = text, Margin = new(0, 4, 8, 4) }, quiet ? "Quiet" : null, action);
    // A thin grey underline that turns black and thicker under the mouse.
    static Button LinkOf(string text, Action action)
    {
        static Color Shade(string name) => ((SolidColorBrush)Application.Current.Resources[name]).Color;
        var ink = new SolidColorBrush(Shade("Off")); var pen = new Pen(ink, 1);
        var underline = new TextDecorationCollection { new TextDecoration(TextDecorationLocation.Underline, pen, 2, TextDecorationUnit.Pixel, TextDecorationUnit.Pixel) };
        var link = Styled(new Button { Content = new TextBlock { Text = text, TextDecorations = underline }, Margin = new(-4, 0, 14, 0), HorizontalAlignment = HorizontalAlignment.Left }, "Link", action);
        void Stress(bool on)
        {
            var time = TimeSpan.FromMilliseconds(Motion ? 150 : 0);
            ink.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(Shade(on ? "Fg" : "Off"), time)); pen.BeginAnimation(Pen.ThicknessProperty, new DoubleAnimation(on ? 2 : 1, time));
        }
        link.MouseEnter += (_, _) => Stress(true); link.MouseLeave += (_, _) => Stress(false);
        return link;
    }
    // Starts from the value on screen, so a change of mind halfway does not jump.
    static DoubleAnimationUsingKeyFrames Glide(double to, int ms, Action? end = null)
    {
        var glide = new DoubleAnimationUsingKeyFrames { KeyFrames = { new SplineDoubleKeyFrame(to, TimeSpan.FromMilliseconds(ms), new KeySpline(.32, .72, 0, 1)) } };
        if (end != null) glide.Completed += (_, _) => end();
        return glide;
    }
    static void Fold(FrameworkElement part, bool open, bool moving)
    {
        double from = part.Visibility == Visibility.Visible ? part.ActualHeight : 0;
        part.Tag = open; part.ClipToBounds = true;
        void End()
        {
            if (part.Tag is not bool now || now != open) return;
            part.BeginAnimation(HeightProperty, null); part.Height = double.NaN; part.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        }
        if (!moving || !Motion) { End(); return; }
        part.BeginAnimation(HeightProperty, null); part.Height = double.NaN; part.Visibility = Visibility.Visible;
        part.Measure(new(((FrameworkElement)part.Parent).ActualWidth, double.PositiveInfinity)); double full = part.DesiredSize.Height;
        part.Height = from; part.BeginAnimation(HeightProperty, Glide(open ? full : 0, 240, End));
    }
    static Button Styled(Button button, string? style, Action action)
    {
        if (style != null) button.SetResourceReference(StyleProperty, style);
        button.Click += (_, _) => action(); return button;
    }

    // From 19 up a text is a title and takes the title face.
    TextBlock LabelOf(string text, double size = 17, Brush? color = null)
    {
        var label = new TextBlock { Text = text, FontSize = size, Foreground = color ?? Fg, TextWrapping = TextWrapping.Wrap, Margin = new(0, 3, 0, 3) };
        if (size >= 19) { label.FontFamily = Serif; label.FontWeight = FontWeights.Medium; label.LineHeight = size * 1.25; }
        return label;
    }
    TextBlock Hint(string text) { var hint = LabelOf(text, 15, Dim); hint.MaxWidth = 560; hint.HorizontalAlignment = HorizontalAlignment.Left; hint.Margin = new(0, 1, 0, 4); return hint; }

    // Rows go to the page, or to the group being filled.
    Panel into = new StackPanel();
    void Put(UIElement item) => into.Children.Add(item);
    void Label(string text, double size = 17) => Put(LabelOf(text, size));
    void Heading(string text) { var title = LabelOf(text, 35); title.Margin = new(0, 8, 0, 16); Put(title); }
    void Row(params UIElement[] items)
    {
        var row = new WrapPanel { Margin = new(0, 2, 0, 6) };
        foreach (var item in items) row.Children.Add(item);
        Put(row);
    }
    Border Ruled(UIElement child, Thickness padding) => new() { Child = child, Padding = padding, BorderBrush = Rule, BorderThickness = new(0, 1, 0, 0) };
    static Grid Columns(params GridLength[] widths)
    {
        var grid = new Grid();
        foreach (var width in widths) grid.ColumnDefinitions.Add(new() { Width = width });
        return grid;
    }
    static T At<T>(Grid grid, int column, T item) where T : UIElement { Grid.SetColumn(item, column); grid.Children.Add(item); return item; }
    static readonly GridLength Fill = new(1, GridUnitType.Star);

    void Group(string title, Action fill)
    {
        var before = into;
        var grid = Columns(new(170), new(20), Fill);
        At(grid, 0, LabelOf(title, 21)).Margin = new(0, 6, 0, 0);
        var rows = At(grid, 2, new StackPanel());
        before.Children.Add(Ruled(grid, new(0, 18, 0, 20)));
        into = rows; fill(); into = before;
    }
    // A name and its hint on the left, a control on the right.
    StackPanel Option(string name, string? hint, FrameworkElement control)
    {
        var grid = Columns(Fill, GridLength.Auto); grid.MinHeight = 44; grid.Margin = new(0, 0, 0, 5);
        var words = At(grid, 0, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 20, 0) });
        words.Children.Add(LabelOf(name));
        if (hint != null) words.Children.Add(Hint(hint));
        if (control is Button) control.Margin = new();
        At(grid, 1, control).VerticalAlignment = VerticalAlignment.Center;
        Put(grid); return words;
    }
    void Select(string name, string[] items, int index, Action<int> change, string? hint = null) => Option(name, hint, Choice(name, items, index, change));
    ComboBox Choice(string name, string[] items, int index, Action<int> change, double width = 232)
    {
        var box = new ComboBox { ItemsSource = items, SelectedIndex = Math.Clamp(index, 0, items.Length - 1), Width = width };
        System.Windows.Automation.AutomationProperties.SetName(box, name);
        box.SelectionChanged += (_, _) => { if (box.SelectedIndex >= 0) { change(box.SelectedIndex); Save(); } };
        bool ready = false;
        box.Loaded += (_, _) =>
        {
            if (ready || box.Template.FindName("PART_Popup", box) is not Popup popup || box.Template.FindName("Chevron", box) is not Path chevron) return;
            ready = true; var turn = new RotateTransform(); chevron.RenderTransform = turn;
            void Turn(double angle) { if (Motion) turn.BeginAnimation(RotateTransform.AngleProperty, Glide(angle, 220)); else turn.Angle = angle; }
            popup.Opened += (_, _) => { Turn(180); if (Motion) Unroll(box, (FrameworkElement)popup.Child); };
            popup.Closed += (_, _) => Turn(0);
        };
        return box;
    }
    // The list unrolls from its field, upwards when Windows had to place it above.
    static void Unroll(ComboBox box, FrameworkElement sheet)
    {
        var size = sheet.RenderSize; bool above = sheet.PointToScreen(new()).Y < box.PointToScreen(new()).Y;
        var shown = new ScaleTransform(1, 0, 0, above ? size.Height : 0); var clip = new RectangleGeometry(new(size), 14, 14) { Transform = shown };
        sheet.Clip = clip; shown.BeginAnimation(ScaleTransform.ScaleYProperty, Glide(1, 240, () => { if (sheet.Clip == clip) sheet.Clip = null; }));
    }
    StackPanel Slide(string name, double value, double least, double most, double step, Func<double, string> show, Action<double> change)
    {
        var slider = new Slider { Minimum = least, Maximum = most, TickFrequency = step, IsSnapToTickEnabled = true, SmallChange = step, LargeChange = step * 5, Value = value, Width = 172 };
        var shown = LabelOf(show(value)); shown.Width = 46; shown.Margin = new(14, 0, 0, 0); shown.TextAlignment = TextAlignment.Right; shown.VerticalAlignment = VerticalAlignment.Center;
        System.Windows.Automation.AutomationProperties.SetName(slider, name); System.Windows.Automation.AutomationProperties.SetItemStatus(slider, shown.Text);
        slider.ValueChanged += (_, e) => { shown.Text = show(e.NewValue); System.Windows.Automation.AutomationProperties.SetItemStatus(slider, shown.Text); change(e.NewValue); Save(); };
        return new() { Orientation = Orientation.Horizontal, Children = { slider, shown } };
    }
    void Check(string name, bool value, Action<bool> change, string? hint = null)
    {
        var words = new StackPanel { Children = { LabelOf(name) } };
        if (hint != null) words.Children.Add(Hint(hint));
        var box = new CheckBox { Content = words, IsChecked = value, MinHeight = 44, Margin = new(0, 0, 0, 5) };
        System.Windows.Automation.AutomationProperties.SetName(box, name);
        if (hint != null) System.Windows.Automation.AutomationProperties.SetHelpText(box, hint);
        box.Click += (_, _) => { try { change(box.IsChecked == true); Save(); } catch (Exception e) { box.IsChecked = value; Error(e); } };
        Put(box);
    }
    // "2,2 GiB" reads "2,2 Gio" in French.
    string Units(string text) => o.English ? text : text.Replace("GiB", "Gio").Replace("MiB", "Mio");
    void CheckTheme()
    {
        foreach (var (family, weight, name) in new[] { (Sans, FontWeights.Normal, "Source Sans 3"), (Sans, FontWeights.SemiBold, "Source Sans 3"), (Serif, FontWeights.Medium, "Literata 36pt") })
            if (!new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal).TryGetGlyphTypeface(out var face) || !face.Win32FamilyNames.Values.Concat(face.FamilyNames.Values).Any(n => n.StartsWith(name)) || face.Weight != weight)
                throw new Exception("Font " + name);
        if (Logo.Small.IsEmpty() || Logo.Mark.IsEmpty()) throw new Exception("Logo");
        foreach (bool light in new[] { true, false }) { using var icon = Logo.Tray(light); if (icon.Width < 16) throw new Exception("Tray icon"); }
        bool english = o.English; o.English = false;
        if (KeyName("Space") + KeyName("Shift") + KeyName("F9") != "EspaceMajF9" || Units("2 GiB") != "2 Gio") throw new Exception("French names");
        o.English = english;
        // Every model on this PC can be reached, whatever the advice is.
        var list = new StackPanel(); RenderModels(list);
        static IEnumerable<string> Texts(DependencyObject item) => LogicalTreeHelper.GetChildren(item).OfType<DependencyObject>().SelectMany(Texts).Prepend((item as TextBlock)?.Text ?? "");
        var shown = Texts(list).ToHashSet();
        if (Model.All.FirstOrDefault(m => m.Installed && !shown.Contains(m.Name)) is { } lost) throw new Exception("Model not listed " + lost.Name);
        // In the smallest window, a name stays on one line and the row stays short.
        var narrow = ModelRow(Model.All[0], "en"); narrow.Measure(new(560, double.PositiveInfinity)); narrow.Arrange(new(narrow.DesiredSize)); narrow.UpdateLayout(); narrow.Measure(new(560, double.PositiveInfinity));
        if (narrow.DesiredSize.Height is < 40 or > 130) throw new Exception("Narrow model row " + narrow.DesiredSize.Height);
    }
    string KeyName(string key) => key.Trim() switch { "Space" => T("Espace", "Space"), "Shift" => T("Maj", "Shift"), "Windows" => "Win", var other => other };
    WrapPanel Keys()
    {
        var row = new WrapPanel { Margin = new(0, 0, -7, 0) };
        foreach (string key in o.Shortcut.Split('+'))
        {
            var label = LabelOf(KeyName(key), 16); label.FontWeight = FontWeights.SemiBold; label.Margin = new();
            row.Children.Add(new Border { Background = page == SetupPage ? Bg : Soft, BorderBrush = Rule, BorderThickness = new(0, 0, 0, 2), CornerRadius = new(9), Padding = new(15, 5, 15, 5), Margin = new(0, 3, 7, 3), Child = label });
        }
        System.Windows.Automation.AutomationProperties.SetName(row, o.Shortcut);
        return row;
    }

    // Title bar drawn with the page, on top of the standard window behavior.
    readonly Button shrink = new(), grow = new(), shut = new();
    readonly Border side = new() { Width = 200 };
    readonly DockPanel frame = new();
    void BuildFrame()
    {
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 36, GlassFrameThickness = new(0, 0, 0, 1), ResizeBorderThickness = new(6), CornerRadius = new(0), UseAeroCaptionButtons = false });
        side.SetResourceReference(Border.BackgroundProperty, "Soft");
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Height = 36, Margin = new(14, 0, 0, 0), Children = { Logo.Icon(18, Logo.Small), new TextBlock { Text = "HandsFree", FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new(8, 0, 0, 1) } } };
        DockPanel.SetDock(brand, Dock.Top); DockPanel.SetDock(promise, Dock.Bottom);
        promise.Children.Add(promiseText); promise.Children.Add(promiseLaw);
        side.Child = new DockPanel { Children = { brand, promise, new ScrollViewer { Content = menu, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false } } };
        DockPanel.SetDock(side, Dock.Left);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var (button, data, style, action) in new (Button, string, string, Action)[] { (shrink, "M0 5H10", "Caption", () => WindowState = WindowState.Minimized), (grow, "", "Caption", Enlarge), (shut, "M0 0 10 10M10 0 0 10", "Close", Close) })
        {
            if (data != "") button.Content = IconOf(data, 10, 1);
            Styled(button, style, action); buttons.Children.Add(button);
        }
        DockPanel.SetDock(buttons, Dock.Top); DockPanel.SetDock(footer, Dock.Bottom);
        scroll.Content = pages; scroll.Focusable = false;
        transferDock.SetResourceReference(Border.BackgroundProperty, "Bg"); transferDock.SetResourceReference(Border.BorderBrushProperty, "Rule");
        transferDock.RenderTransform = transferShift; transferDock.Child = new Grid { Children = { transferBar, transferLine } };
        frame.Children.Add(side); frame.Children.Add(new Grid { ClipToBounds = true, Children = { new DockPanel { Children = { buttons, footer, scroll } }, transferDock } });
        Content = frame;
        scroll.SizeChanged += (_, _) => Center();
        StateChanged += (_, _) => Fit(); Fit();
    }
    // In a wide window the text stays in a column while the line of the logo still crosses the page.
    Logo? hero;
    void Center()
    {
        double extra = Math.Max(0, (scroll.ActualWidth - 1080) / 2);
        pages.Margin = new(36 + extra, 0, 44 + extra, 12); footer.Margin = new(36 + extra, 0, 44 + extra, held ? DockHeight + 7 : 14);
        transferLine.Margin = new(36 + extra, 0, 44 + extra, 0); SayTransfer();
        if (hero != null) hero.Margin = new(-pages.Margin.Left, -6, -pages.Margin.Right, 8);
    }
    void Enlarge() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void Fit()
    {
        bool full = WindowState == WindowState.Maximized;
        // A maximized window overflows the screen by the width of its invisible border.
        frame.Margin = full ? Desktop.Overflow(handle, VisualTreeHelper.GetDpi(this).DpiScaleX) : new();
        grow.Content = IconOf(full ? "M0 2.500H7.500V10H0ZM2.500 2.500V0H10V7.500H7.500" : "M0 0H10V10H0Z", 10, 1);
        System.Windows.Automation.AutomationProperties.SetName(grow, full ? T("Restaurer", "Restore") : T("Agrandir", "Maximize"));
    }
    // Windows 11 shows its snap layouts over a button that answers as the maximize button.
    nint? Snap(int message, nint w, nint l)
    {
        const int Maximize = 9;
        // A taskbar that hides itself comes back only if a maximized window leaves it a strip of screen.
        // shortcut: only screens no taller than the main one, the system resizes the others by itself. Answer WM_NCCALCSIZE if it matters.
        if (message == 0x24 && Desktop.HiddenTaskbar)
        {
            Marshal.WriteInt32(l, 12, System.Windows.Forms.Screen.FromHandle(handle).Bounds.Height - 2); Marshal.WriteInt32(l, 20, 0);
        }
        bool inside = false;
        if (message == 0x84 && grow.IsVisible)
        {
            var p = grow.PointFromScreen(new((short)(l & 0xffff), (short)(l >> 16 & 0xffff)));
            inside = p.X >= 0 && p.Y >= 0 && p.X < grow.ActualWidth && p.Y < grow.ActualHeight;
        }
        if (message is 0x84 or 0x2a2) { if (inside) grow.Background = Rule; else grow.ClearValue(BackgroundProperty); }
        if (inside) return Maximize;
        if (message == 0xa2 && w == Maximize) Enlarge();
        return message is 0xa1 or 0xa2 && w == Maximize ? 0 : null;
    }
}
