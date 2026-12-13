using System.Collections.Generic;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

// What the application and its installer window share. The installer is compiled for the .NET Framework of Windows, see build.ps1.
static class Look
{
#if SETUP
    static readonly Uri pack = new(AppDomain.CurrentDomain.BaseDirectory);
    const string Folder = "./#";
#else
    static readonly Uri pack = new("pack://application:,,,/");
    const string Folder = "./fonts/#";
#endif
    public static readonly FontFamily Sans = new(pack, Folder + "Source Sans 3, Segoe UI"), Serif = new(pack, Folder + "Literata 36pt, Georgia");
    public static readonly Brush Night = ColorOf("#141516"), Listening = ColorOf("#FF5A48");
    public const string CheckMark = "M4 10.5 8 14.5 16 5.5", Arrow = "M5 8 10 13 15 8";
    public const string WindowTitle = "HandsFree · Nexko";
    public static bool Motion => SystemParameters.ClientAreaAnimation;
    // A laptop screen at 150 % is shorter than the usual window.
    public static double Tall => Math.Min(780, SystemParameters.WorkArea.Height - 16);
    public static SolidColorBrush ColorOf(string hex) { var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); brush.Freeze(); return brush; }
    public static void UseColors(bool dark)
    {
        foreach (var (name, light, night) in new[] {
            ("Fg", "#141516", "#F3F3F1"), ("Bg", "#FFFFFF", "#151617"), ("Soft", "#F3F3F2", "#1E2021"), ("Dim", "#5A5E60", "#ADB2B4"), ("Rule", "#DCDEDD", "#383B3D"),
            ("Off", "#85898B", "#73787A"), ("Focus", "#2A6DF0", "#7FAEFF"), ("Alert", "#B3261E", "#FFB4AB") })
            Application.Current.Resources[name] = ColorOf(dark ? night : light);
    }
    public static Brush Tone(string name) => (Brush)Application.Current.Resources[name];

    public static Path IconOf(string data, double size = 20, double width = 1.7)
    {
        var icon = new Path { Data = Geometry.Parse(data), Width = size, Height = size, StrokeThickness = width, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center };
        icon.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding { Path = new("(0)", System.Windows.Documents.TextElement.ForegroundProperty), RelativeSource = System.Windows.Data.RelativeSource.Self });
        return icon;
    }
    public static StackPanel Brand() => new() { Orientation = Orientation.Horizontal, Height = 36, Margin = new(14, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Children = { Logo.Icon(18, Logo.Small), new TextBlock { Text = "HandsFree", FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new(8, 0, 0, 1) } } };
    public static Button ButtonOf(string text, Action action, bool quiet = false) => Styled(new Button { Content = text, Margin = new(0, 4, 8, 4) }, quiet ? "Quiet" : null, action);
    // The one thing to do on a step.
    public static Button BigButton(string text, Action action, bool quiet = false)
    {
        var button = ButtonOf(text, action, quiet);
        button.FontSize = 20; button.MinHeight = 54; button.Padding = new(30, 8, 30, 10); button.Margin = new(0); button.IsDefault = true;
        button.Resources["Round"] = new CornerRadius(27); button.SetResourceReference(FrameworkElement.FocusVisualStyleProperty, "BigRing");
        return button;
    }
    // A thin grey underline that turns black and thicker under the mouse.
    public static Button LinkOf(string text, Action action)
    {
        static Color Shade(string name) => ((SolidColorBrush)Tone(name)).Color;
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
    public static Button Styled(Button button, string? style, Action action)
    {
        if (style != null) button.SetResourceReference(FrameworkElement.StyleProperty, style);
        button.Click += (_, _) => action(); return button;
    }
    // Starts from the value on screen, so a change of mind halfway does not jump.
    public static DoubleAnimationUsingKeyFrames Glide(double to, int ms, Action? end = null)
    {
        var glide = new DoubleAnimationUsingKeyFrames { KeyFrames = { new SplineDoubleKeyFrame(to, TimeSpan.FromMilliseconds(ms), new KeySpline(.32, .72, 0, 1)) } };
        if (end != null) glide.Completed += (_, _) => end();
        return glide;
    }
    // Calls `frame` before each image with the milliseconds since the last one, until it answers false.
    public static Task Frames(Func<double, bool> frame)
    {
        var end = new TaskCompletionSource<bool>(); var clock = Stopwatch.StartNew(); double last = 0;
        void Beat(object? sender, EventArgs e)
        {
            double now = clock.Elapsed.TotalMilliseconds, past = now - last; last = now;
            if (past <= 0 || frame(past)) return;
            CompositionTarget.Rendering -= Beat; end.TrySetResult(true);
        }
        CompositionTarget.Rendering += Beat;
        return end.Task;
    }
    public static Task Run(int ms, Action<double> step)
    {
        double time = 0;
        if (!Motion) { step(1); return Task.CompletedTask; }
        return Frames(past => { time += past; double p = Math.Min(1, time / ms); step(p < .5 ? 4 * p * p * p : 1 - Math.Pow(2 - 2 * p, 3) / 2); return p < 1; });
    }
}

// One step of the installation or of the first launch: a title and a sentence, and what to do about them on the right.
sealed class Scene : StackPanel
{
    readonly TextBlock title = new() { FontFamily = Look.Serif, FontWeight = FontWeights.Medium, FontSize = 45, LineHeight = 54, TextWrapping = TextWrapping.Wrap, Margin = new(0, 6, 0, 8) },
        text = new() { FontSize = 19, LineHeight = 27, TextWrapping = TextWrapping.Wrap, MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left };
    readonly StackPanel actions = new() { Margin = new(40, 14, 0, 0) };
    public Scene(string title, string text, params Button[] actions)
    {
        var row = new Grid { ColumnDefinitions = { new(), new() { Width = GridLength.Auto } } };
        Grid.SetColumn(this.actions, 1); row.Children.Add(new StackPanel { Children = { this.title, this.text } }); row.Children.Add(this.actions); Children.Add(row);
        this.text.SetResourceReference(TextBlock.ForegroundProperty, "Dim");
        System.Windows.Automation.AutomationProperties.SetLiveSetting(this.text, System.Windows.Automation.AutomationLiveSetting.Polite);
        Say(title, text, actions);
    }
    public string Text { set { if (text.Text != value) text.Text = value; } }
    public void Say(string title, string text, params Button[] actions)
    {
        this.title.Text = title; Text = text; this.actions.Children.Clear();
        foreach (var action in actions) { action.HorizontalAlignment = HorizontalAlignment.Right; if (!action.IsDefault) action.Margin = new(0, 10, -4, 0); this.actions.Children.Add(action); }
    }
    public void Add(UIElement part, double gap) => Children.Add(new Border { Child = part, Margin = new(0, gap, 0, 0) });
    // The title first, then the sentence, what to do and the rest.
    public void Appear()
    {
        if (!Look.Motion) return;
        int n = 0;
        foreach (var part in new FrameworkElement[] { title, text, actions }.Concat(Children.OfType<Border>()))
        {
            var rise = new TranslateTransform(0, 10); part.RenderTransform = rise; part.Opacity = 0; int wait = 50 * n++;
            DoubleAnimationUsingKeyFrames Move(double from, double to) => new() { KeyFrames = { new DiscreteDoubleKeyFrame(from, TimeSpan.Zero), new DiscreteDoubleKeyFrame(from, TimeSpan.FromMilliseconds(wait)), new SplineDoubleKeyFrame(to, TimeSpan.FromMilliseconds(wait + 320), new KeySpline(.23, 1, .32, 1)) } };
            part.BeginAnimation(OpacityProperty, Move(0, 1)); rise.BeginAnimation(TranslateTransform.YProperty, Move(10, 0));
        }
    }
}
