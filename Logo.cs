using System.Collections.Generic;
using System.Text;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

// The owner's logo as geometry, in the coordinates of logo.svg. One line crosses the window behind the hand.
sealed class Logo : FrameworkElement
{
    const double Line = 2.5;
    const string HandPath = "F1M266 555.5C267.4 555.0 272.4 554.6 274.5 552.5C276.6 550.4 277.7 548.4 278.5 543.0C279.3 537.6 279.7 527.0 279.5 520.0C279.3 513.0 278.9 507.5 277.5 501.0C276.1 494.5 275.2 488.2 271.0 481.0C266.8 473.8 260.2 466.2 252.5 457.5C244.8 448.8 232.6 437.2 225.0 428.5C217.4 419.8 212.0 413.8 207.0 405.0C202.0 396.2 199.3 387.3 195.0 376.0C190.7 364.7 185.7 348.2 181.0 337.0C176.3 325.8 171.7 316.8 167.0 309.0C162.3 301.2 156.1 295.5 153.0 290.5C149.9 285.5 148.4 282.3 148.2 279.0C148.0 275.7 150.0 272.5 152.0 270.8C154.0 269.1 156.2 268.9 160.0 269.0C163.8 269.1 169.7 269.6 175.0 271.5C180.3 273.4 186.7 276.8 192.0 280.5C197.3 284.2 202.2 288.6 207.0 294.0C211.8 299.4 216.7 307.2 221.0 313.0C225.3 318.8 229.2 324.8 233.0 329.0C236.8 333.2 242.2 336.5 244.0 338.0C244.2 331.2 244.8 314.2 245.2 297.0C245.6 279.8 246.1 257.8 246.3 235.0C246.5 212.2 246.3 177.2 246.6 160.0C246.9 142.8 246.9 139.1 248.0 132.0C249.1 124.9 250.5 120.6 253.0 117.5C255.5 114.4 259.3 113.4 263.0 113.2C266.7 113.0 271.6 114.4 275.0 116.5C278.4 118.6 281.7 121.2 283.5 126.0C285.3 130.8 285.2 135.2 285.8 145.0C286.4 154.8 286.4 169.8 287.0 185.0C287.6 200.2 289.0 227.5 289.4 236.0C289.7 228.3 291.0 205.2 291.2 190.0C291.4 174.8 290.7 157.8 290.6 145.0C290.5 132.2 289.7 120.2 290.8 113.0C291.9 105.8 294.3 104.5 297.5 102.0C300.7 99.5 305.8 98.1 310.0 98.0C314.2 97.9 319.8 99.2 323.0 101.5C326.2 103.8 327.8 105.6 329.0 112.0C330.2 118.4 330.1 127.8 330.4 140.0C330.7 152.2 330.4 169.7 331.0 185.0C331.6 200.3 333.5 224.2 334.0 232.0C334.4 225.0 335.8 203.7 336.2 190.0C336.6 176.3 336.2 159.7 336.4 150.0C336.6 140.3 336.1 136.6 337.3 132.0C338.5 127.4 340.8 124.6 343.5 122.5C346.2 120.4 349.8 119.3 353.5 119.5C357.2 119.7 362.8 120.9 366.0 123.5C369.2 126.1 371.5 128.9 373.0 135.0C374.5 141.1 374.8 150.0 375.2 160.0C375.6 170.0 375.4 181.3 375.6 195.0C375.8 208.7 376.4 234.2 376.6 242.0L379.5 242C379.9 237.5 381.1 222.0 381.6 215.0C382.2 208.0 381.7 204.2 382.8 200.0C383.9 195.8 386.0 192.2 388.5 190.0C391.0 187.8 394.6 186.8 398.0 187.0C401.4 187.2 406.2 188.8 409.0 191.5C411.8 194.2 413.3 197.4 414.5 203.0C415.7 208.6 415.9 214.7 416.0 225.0C416.1 235.3 415.2 251.0 415.0 265.0C414.8 279.0 414.8 301.7 414.8 309.0C415.9 310.8 419.9 314.3 421.5 320.0C423.1 325.7 423.8 333.3 424.5 343.0C425.2 352.7 425.8 363.2 426.0 378.0C426.2 392.8 426.6 418.2 425.8 432.0C425.0 445.8 423.8 452.0 421.0 461.0C418.2 470.0 412.5 478.5 409.0 486.0C405.5 493.5 401.9 499.5 400.0 506.0C398.1 512.5 397.8 518.5 397.6 525.0C397.4 531.5 398.2 540.2 399.0 545.0C399.8 549.8 400.7 551.8 402.5 553.5C404.3 555.2 408.8 555.2 410.0 555.5";
    const string CreasePath = "M244 338C245.7 339.8 251.3 344.2 254.0 349.0C256.7 353.8 259.0 364.0 260.0 367.0";
    const string WavePath = "L52 310L60.5 283L75 340L88.7 267L96.5 312L103.5 299L111 345L120.7 223L134 387L142.5 301L150 316L156 310L162 310L172 203L181 300V310H446.4L453.9 340L462.4 270L473.9 395L488.4 203L498.4 310L504.4 310L510.4 316L517.9 301L526.4 387L539.7 223L549.4 345L556.9 299L563.9 312L571.7 267L585.4 340L599.9 283L608.4 310";
    const string BodyPath = "F1M266.5 278C268 258 275 245 286 236C298 226 312 218.300 330 218.300C348 218.300 362 226 374 236C385 245 392 258 393.500 278V377C392 397 385 410 374 419C362 429 348 432 330 432C312 432 298 429 286 419C275 410 268 397 266.500 377z";
    const string StandPath = "F1M319.300 415H340.700V500C342 520 345 533 352 540C358 546 365 550 371 554H289C295 550 302 546 308 540C315 533 318 520 319.300 500zM313.500 429.500C317 431 324 437 324 451V470C324 484 317 490 313.500 491.500C309 489 306.800 475 306.800 460.500S309 432 313.500 429.500zM346.500 429.500C351 432 353.200 446 353.200 460.500S351 489 346.500 491.500C343 490 336 484 336 470V451C336 437 343 431 346.500 429.500z";
    static readonly Geometry hand = Frozen(Geometry.Parse(HandPath)), crease = Frozen(Geometry.Parse(CreasePath)), floor = Frozen(Geometry.Parse("M38 555.5H266M410 555.5H622")),
        line = Frozen(Geometry.Parse(Breath())), slots = Frozen(Slots()), body = Geometry.Parse(BodyPath), stand = Geometry.Parse(StandPath),
        grille = Cut(body, slots), mic = Frozen(Cut(grille, Geometry.Empty, stand));
    // Solid hand for small sizes, with the microphone cut out. Its grille disappears below 48 pixels.
    public static readonly Geometry Small = Frozen(Cut(Geometry.Parse(HandPath + "z"), Merge(body, stand)));
    public static readonly Geometry Mark = Frozen(Cut(Geometry.Parse(HandPath + "z"), Merge(Merge(body, body.GetWidenedPathGeometry(new Pen(Brushes.Black, 3))), stand), Geometry.Combine(body, slots, GeometryCombineMode.Intersect, null)));
    static readonly Brush fade = Fade();

    static Geometry Frozen(Geometry g) { g.Freeze(); return g; }
    static Geometry Merge(Geometry a, Geometry b) => Geometry.Combine(a, b, GeometryCombineMode.Union, null);
    static Geometry Cut(Geometry from, Geometry hole, Geometry? extra = null)
    {
        Geometry left = Geometry.Combine(from, hole, GeometryCombineMode.Exclude, null);
        return extra == null ? left : Merge(left, extra);
    }
    static Geometry Slots()
    {
        var all = new GeometryGroup { FillRule = FillRule.Nonzero };
        void Slot(double x, double y, double width, double height) => all.Children.Add(new RectangleGeometry(new(x, y, width, height), 1.5, 1.5));
        foreach (double x in new[] { 284.8, 304.9, 325.2, 345.6, 365.8 })
        {
            Slot(x, 205, 9.5, 54);
            Slot(x, 397, 9.5, x == 325.2 ? 13.5 : 48);
        }
        for (int i = 0; i < 5; i++) { Slot(272.3, 282.5 + 20.4 * i, 51.9, 9.4); Slot(335.8, 282.5 + 20.4 * i, 51.9, 9.4); }
        return all;
    }
    // Away from the hand the line keeps moving a little, like a voice fading out.
    static string Breath()
    {
        var path = new StringBuilder();
        static double Ripple(double d, double phase) => Math.Min(1, d / 70) * (3 + 9 * Math.Exp(-d / 230)) *
            (.55 * Math.Sin(d / 17 + phase) + .3 * Math.Sin(d / 9.7 + 2 * phase + 1) + .35 * Math.Sin(d / 41 + 3 * phase));
        const int reach = 1500, step = 5;
        for (int d = reach; d > 0; d -= step) path.Append(FormattableString.Invariant($"{(d == reach ? 'M' : 'L')}{52 - d} {310 + Ripple(d, 0):0.##}"));
        path.Append(WavePath);
        for (int d = step; d <= reach; d += step) path.Append(FormattableString.Invariant($"L{608.4 + d} {310 + Ripple(d, 2.1):0.##}"));
        return path.ToString();
    }
    static Brush Fade()
    {
        var faint = Color.FromArgb(31, 0, 0, 0);
        var brush = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new(-440, 0), EndPoint = new(1100, 0), GradientStops = { new(faint, 0), new(Colors.Black, .3), new(Colors.Black, .7), new(faint, 1) } };
        brush.Freeze(); return brush;
    }

    // The same line in motion, for the installation and the first launch. At rest, 0 crosses the window and 1 is back where the hand starts.
    // The hand is then drawn in one stroke, the microphone fills up, and the line follows a voice.
    public double? Rest = null;
    public double Drawn = 1, Filled = 1, Voice = 1, Aim = 1;
    public Brush? Tint = null;
    double time;
    static readonly Lazy<(Point[] Points, double[] At)> stroke = new(() => Walk("M38 555.5H266" + HandPath.Substring("F1M266 555.5".Length) + "H622")), fold = new(() => Walk(CreasePath));
    static (Point[], double[]) Walk(string data)
    {
        var points = new List<Point>(); var at = new List<double>();
        foreach (var figure in Geometry.Parse(data).GetFlattenedPathGeometry(.05, ToleranceType.Absolute).Figures)
            foreach (var point in figure.Segments.SelectMany(s => s is PolyLineSegment many ? many.Points : Enumerable.Repeat(((LineSegment)s).Point, 1)).Prepend(figure.StartPoint))
            {
                at.Add(points.Count == 0 ? 0 : at[at.Count - 1] + (point - points[points.Count - 1]).Length); points.Add(point);
            }
        return (points.ToArray(), at.ToArray());
    }
    internal static Geometry Part((Point[] Points, double[] At) track, double share)
    {
        double end = track.At[track.At.Length - 1] * Math.Max(0, Math.Min(1, share)); int n = 1;
        var part = new StreamGeometry();
        using (var pen = part.Open())
        {
            pen.BeginFigure(track.Points[0], false, false);
            for (; n < track.Points.Length && track.At[n] <= end; n++) pen.LineTo(track.Points[n], true, true);
            if (n < track.Points.Length && end > track.At[n - 1]) pen.LineTo(track.Points[n - 1] + (track.Points[n] - track.Points[n - 1]) * ((end - track.At[n - 1]) / (track.At[n] - track.At[n - 1])), true, true);
        }
        part.Freeze(); return part;
    }
    Geometry Resting(double back)
    {
        double from = -420 + 458 * back, to = 1070 - 1032 * back, y = 310 + 245.5 * back;
        var rest = new StreamGeometry();
        using (var pen = rest.Open())
            for (double x = from; x <= to; x += 6)
            {
                var point = new Point(x, y + (1 - back) * (3.2 * Math.Sin(x / 19 + time / 900) + 2 * Math.Sin(x / 43 - time / 1300)));
                if (x == from) pen.BeginFigure(point, false, false); else pen.LineTo(point, true, true);
            }
        rest.Freeze(); return rest;
    }
    internal static void Check()
    {
        var whole = stroke.Value; double length = whole.At[whole.At.Length - 1];
        if (length < 1500 || Part(whole, 1).Bounds != Part(whole, 2).Bounds || Math.Abs(Part(whole, 1).Bounds.Right - 622) > .01 || Part(whole, 100 / length).Bounds.Right is < 137.9 or > 138.1) throw new Exception("Logo stroke");
    }

    readonly Brush ink, paper;
    public Logo(Brush ink, Brush paper, bool moving = false)
    {
        (this.ink, this.paper) = (ink, paper);
        if (moving)
        {
            var clock = new Stopwatch();
            void Beat(object? sender, EventArgs e)
            {
                double past = clock.Elapsed.TotalMilliseconds; clock.Restart(); if (Look.Motion) time += past;
                // Quick to rise and slower to fall, like the needle of a meter.
                double next = Voice + (Aim - Voice) * (1 - Math.Exp(-past / (Aim > Voice ? 35 : 140)));
                if (Math.Abs(next - Voice) < .0005 && Rest == null) return;
                Voice = next; InvalidateVisual();
            }
            Loaded += (_, _) => { CompositionTarget.Rendering -= Beat; CompositionTarget.Rendering += Beat; }; Unloaded += (_, _) => CompositionTarget.Rendering -= Beat;
        }
        ClipToBounds = true;
        System.Windows.Automation.AutomationProperties.SetName(this, "HandsFree");
    }
    protected override void OnRender(DrawingContext dc)
    {
        double scale = Math.Min(ActualWidth / 652, ActualHeight / 480);
        if (scale <= 0) return;
        Pen Stroke(Brush brush, double width)
        {
            var pen = new Pen(brush, width / scale) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            pen.Freeze(); return pen;
        }
        var pen = Stroke(ink, Line);
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, (ActualWidth - 652 * scale) / 2, (ActualHeight - 480 * scale) / 2 - 85 * scale));
        if (Rest is double back) { dc.PushOpacityMask(fade); dc.DrawGeometry(null, pen, Resting(back)); dc.Pop(); dc.Pop(); return; }
        if (Filled > 0)
        {
            dc.PushOpacityMask(fade); dc.PushOpacity(Math.Min(1, Filled * 2));
            dc.DrawGeometry(null, Tint == null ? pen : Stroke(Tint, Line), Voice == 1 ? line : new GeometryGroup { Children = { line }, Transform = new MatrixTransform(1, 0, 0, Math.Max(.001, Voice), 0, 310 * (1 - Voice)) });
            dc.Pop(); dc.Pop();
            // The paper around the hand keeps the line from touching it.
            dc.DrawGeometry(paper, Stroke(paper, Line + 7), hand);
        }
        if (Drawn >= 1) { dc.DrawGeometry(null, pen, hand); dc.DrawGeometry(null, pen, crease); dc.DrawGeometry(null, pen, floor); }
        else
        {
            if (Drawn > 0) dc.DrawGeometry(null, pen, Part(stroke.Value, Drawn));
            if (Drawn > .9) dc.DrawGeometry(null, pen, Part(fold.Value, (Drawn - .9) * 10));
        }
        dc.PushClip(new RectangleGeometry(new(200, 560 - 360 * Filled, 300, 360 * Filled)));
        dc.DrawGeometry(paper, null, body); dc.DrawGeometry(ink, null, mic);
        dc.Pop(); dc.Pop();
    }

    public static Path Icon(double size, Geometry data)
    {
        var path = new Path { Data = data, Stretch = Stretch.Uniform, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        path.SetBinding(Shape.FillProperty, new System.Windows.Data.Binding { Path = new("(0)", System.Windows.Documents.TextElement.ForegroundProperty), RelativeSource = System.Windows.Data.RelativeSource.Self });
        return path;
    }
    // Windows draws the notification area dark or light independently from the applications.
    public static System.Drawing.Icon Tray(bool light)
    {
        int size = System.Windows.Forms.SystemInformation.SmallIconSize.Width;
        var bounds = Small.Bounds; double scale = size / bounds.Height;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, (size - bounds.Width * scale) / 2 - bounds.X * scale, -bounds.Y * scale));
            dc.DrawGeometry(light ? Brushes.Black : Brushes.White, null, Small);
        }
        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32); bitmap.Render(visual);
        var png = new MemoryStream(); var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(bitmap) } }; encoder.Save(png);
        var icon = new MemoryStream(); var writer = new BinaryWriter(icon);
        foreach (short value in new short[] { 0, 1, 1 }) writer.Write(value);
        foreach (byte value in new byte[] { (byte)size, (byte)size, 0, 0 }) writer.Write(value);
        writer.Write((short)1); writer.Write((short)32); writer.Write((int)png.Length); writer.Write(22); writer.Write(png.ToArray());
        icon.Position = 0; return new(icon);
    }
}
