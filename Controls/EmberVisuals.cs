using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace PulseEye.Controls;

/// <summary>
/// Кулер ГП R1 «Чистый круг» из Ember-редизайна: 7 лопастей, круглый обод, тёмная втулка
/// с янтарным пояском и глазом PulseEye. Лопасти вращаются со скоростью, зависящей от оборотов.
/// </summary>
public sealed class FanR1 : FrameworkElement
{
    private static readonly Geometry Blade = FreezeGeometry(Geometry.Parse(
        "M 282.9 233.6 C 274.2 231.6 266.5 222.4 258.8 214.5 C 251.1 206.5 241.9 196.6 236.7 185.7 C 231.5 174.9 228.1 161.5 227.8 149.3 C 227.5 137.2 230.6 122.5 234.8 112.8 C 239.0 103.2 242.5 97.9 253.0 91.6 C 263.6 85.3 283.0 77.9 297.9 75.0 C 312.7 72.1 328.9 72.3 342.2 74.0 C 355.5 75.7 370.1 79.9 377.6 84.9 C 385.0 90.0 389.1 97.1 386.8 104.1 C 384.6 111.1 371.5 119.1 364.2 127.0 C 356.9 134.9 348.8 143.0 342.9 151.5 C 336.9 160.1 332.3 169.2 328.5 178.3 C 324.7 187.3 322.8 198.0 320.0 206.0 C 317.2 214.0 317.7 221.8 311.5 226.4 C 305.4 231.0 291.7 235.6 282.9 233.6 Z"));
    private static readonly Geometry Eye = FreezeGeometry(Geometry.Parse(
        "M -46 0 C -30 -19 -13 -27 0 -27 C 13 -27 30 -19 46 0 C 30 19 13 27 0 27 C -13 27 -30 19 -46 0 Z"));
    private static readonly Geometry Pulse = FreezeGeometry(Geometry.Parse("M -15 0 H -7 L -3.2 -10 L 1.2 10 L 5.2 0 H 15"));
    private static readonly Geometry Lead = FreezeGeometry(Geometry.Parse(
        "M 282.9,233.6 C 278.9,230.4 266.5,222.4 258.8,214.5 C 251.1,206.5 241.9,196.6 236.7,185.7 C 231.5,174.9 228.1,161.5 227.8,149.3 C 227.5,137.2 230.6,122.5 234.8,112.8 C 239.0,103.2 242.5,97.9 253.0,91.6 C 263.6,85.3 290.4,77.8 297.9,75.0"));
    private static readonly Geometry Trail = FreezeGeometry(Geometry.Parse(
        "M 342.2,74.0 C 348.1,75.8 370.1,79.9 377.6,84.9 C 385.0,90.0 389.1,97.1 386.8,104.1 C 384.6,111.1 371.5,119.1 364.2,127.0 C 356.9,134.9 348.8,143.0 342.9,151.5 C 336.9,160.1 332.3,169.2 328.5,178.3 C 324.7,187.3 321.4,201.4 320.0,206.0"));
    private static readonly Geometry Ridge = FreezeGeometry(Geometry.Parse(
        "M 293.7,219.4 C 289.9,213.2 276.4,195.5 270.6,182.6 C 264.8,169.7 259.0,155.0 259.0,142.2 C 259.1,129.3 264.3,115.1 270.9,105.6 C 277.5,96.0 294.1,88.4 298.8,85.0"));
    private static readonly Geometry FrameArcHi = FreezeGeometry(Geometry.Parse("M 48.9,231.9 A 285,285 0 0 1 280.3,37.8"));
    private static readonly Geometry FrameArcHi2 = FreezeGeometry(Geometry.Parse("M 83.2,233.8 A 252,252 0 0 1 267.6,73.5"));
    private static readonly Geometry FrameArcShadow = FreezeGeometry(Geometry.Parse("M 599.7,369.3 A 284,284 0 0 1 393.5,594.3"));
    private static readonly Geometry FrameRing = FreezeGeometry(new EllipseGeometry(new Point(320, 320), 269, 269));
    private static readonly Geometry FrameEdgeRing = FreezeGeometry(new EllipseGeometry(new Point(320, 320), 290, 290));
    private static readonly Geometry WellRing = FreezeGeometry(new EllipseGeometry(new Point(320, 320), 248, 248));
    private static readonly Geometry OuterRing = FreezeGeometry(new EllipseGeometry(new Point(320, 320), 292, 292));
    private static readonly Geometry HubRing94 = FreezeGeometry(new EllipseGeometry(new Point(320, 320), 94, 94));
    private static readonly Geometry HubRing84 = FreezeGeometry(new EllipseGeometry(new Point(320, 320), 84, 84));
    private static readonly Geometry HubRing88 = FreezeGeometry(new EllipseGeometry(new Point(320, 320), 88, 88));
    private static readonly Geometry HubDisk = FreezeGeometry(new EllipseGeometry(new Point(320, 320), 96, 96));

    private static readonly Brush ShroudBrush = Freeze(new LinearGradientBrush(new GradientStopCollection
    {
        new(Color.FromRgb(0x34, 0x38, 0x3C), 0.0),
        new(Color.FromRgb(0x27, 0x2A, 0x2E), 0.32),
        new(Color.FromRgb(0x27, 0x2A, 0x2E), 0.74),
        new(Color.FromRgb(0x0F, 0x11, 0x13), 1.0),
    }, new Point(80, 50), new Point(570, 610)) { MappingMode = BrushMappingMode.Absolute });

    private static readonly Brush FrameEdgeBrush = Freeze(new LinearGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb(0x75, 0xFF, 0xFF, 0xFF), 0.0),
        new(Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF), 0.35),
        new(Color.FromArgb(0x14, 0x00, 0x00, 0x00), 0.65),
        new(Color.FromArgb(0x75, 0x00, 0x00, 0x00), 1.0),
    }, new Point(0, 0), new Point(1, 1)) { MappingMode = BrushMappingMode.RelativeToBoundingBox });

    private static readonly Brush BladeBrush = Freeze(new RadialGradientBrush(new GradientStopCollection
    {
        new(Color.FromRgb(0x4A, 0x4F, 0x55), 0.0),
        new(Color.FromRgb(0x2E, 0x32, 0x37), 0.38),
        new(Color.FromRgb(0x11, 0x13, 0x15), 0.78),
        new(Color.FromRgb(0x11, 0x13, 0x15), 1.0),
    })
    {
        Center = new Point(235, 170),
        GradientOrigin = new Point(235, 170),
        RadiusX = 420,
        RadiusY = 420,
        MappingMode = BrushMappingMode.Absolute,
    });

    private static readonly Brush AoBrush = Freeze(new RadialGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb(0x38, 0, 0, 0), 0.56),
        new(Color.FromArgb(0x00, 0, 0, 0), 1.0),
    })
    {
        Center = new Point(320, 320), GradientOrigin = new Point(320, 320), RadiusX = 172, RadiusY = 172,
        MappingMode = BrushMappingMode.Absolute,
    });

    private static readonly Brush HubBrush = Freeze(new LinearGradientBrush(new GradientStopCollection
    {
        new(Color.FromRgb(0x28, 0x2B, 0x2F), 0.0),
        new(Color.FromRgb(0x15, 0x17, 0x1A), 0.5),
        new(Color.FromRgb(0x08, 0x09, 0x0A), 1.0),
    }, new Point(254.72, 235.52), new Point(385.28, 408.32)) { MappingMode = BrushMappingMode.Absolute });

    private static readonly Brush HubLipBrush = Freeze(new RadialGradientBrush(new GradientStopCollection
    {
        new(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0.86),
        new(Color.FromArgb(0x29, 0xFF, 0xFF, 0xFF), 0.97),
        new(Color.FromArgb(0x57, 0xFF, 0xFF, 0xFF), 1.0),
    })
    {
        Center = new Point(320, 320), GradientOrigin = new Point(320, 320), RadiusX = 96, RadiusY = 96,
        MappingMode = BrushMappingMode.Absolute,
    });

    private static readonly Pen FrameEdgePen = FreezePen(FrameEdgeBrush, 2.4, round: true);
    private static readonly Pen WellShadowPen = FreezePen(Color.FromArgb(0x9E, 0, 0, 0), 5);
    private static readonly Pen OuterShadowPen = FreezePen(Color.FromArgb(0x59, 0, 0, 0), 2);
    private static readonly Pen BladeOutlinePen = FreezePen(Color.FromArgb(0x80, 0, 0, 0), 1.1);
    private static readonly Pen HubShadowPen = FreezePen(Color.FromArgb(0x8C, 0, 0, 0), 2);
    private static readonly Pen HubLipPen = FreezePen(Color.FromArgb(0x0F, 0xFF, 0xFF, 0xFF), 1.2);
    private static readonly Pen HubAmberPen = FreezePen(Color.FromArgb(0xBF, 0xFF, 0xB8, 0x6B), 2.6);
    private static readonly Pen ArcHiPen = FreezePen(Color.FromArgb(0x52, 0xFF, 0xFF, 0xFF), 2.8, round: true);
    private static readonly Pen ArcHi2Pen = FreezePen(Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF), 2, round: true);
    private static readonly Pen ArcShadowPen = FreezePen(Color.FromArgb(0x61, 0, 0, 0), 3.4, round: true);
    private static readonly Pen TrailWidePen = FreezePen(Color.FromArgb(0x1F, 0, 0, 0), 19, round: true);
    private static readonly Pen TrailMidPen = FreezePen(Color.FromArgb(0x24, 0, 0, 0), 14, round: true);
    private static readonly Pen TrailCorePen = FreezePen(Color.FromArgb(0x1F, 0, 0, 0), 10, round: true);
    private static readonly Pen RidgeWidePen = FreezePen(Color.FromArgb(0x0F, 0xFF, 0xFF, 0xFF), 12, round: true);
    private static readonly Pen RidgeCorePen = FreezePen(Color.FromArgb(0x0F, 0xFF, 0xFF, 0xFF), 7, round: true);
    private static readonly Pen LeadWidePen = FreezePen(Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF), 8, round: true);
    private static readonly Pen LeadCorePen = FreezePen(Color.FromArgb(0x29, 0xFF, 0xFF, 0xFF), 5.5, round: true);
    private static readonly Pen PulsePen = FreezePen(Color.FromRgb(0xFF, 0xB8, 0x6B), 3.4, round: true);
    private static readonly Brush EyeBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xF6, 0xF2, 0xEA)));
    private static readonly Brush IrisBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x17, 0x19, 0x1C)));
    private static readonly Brush HubInnerPenBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x2E, 0x32, 0x38)));

    private readonly DispatcherTimer _timer;
    private DateTime _lastTick = DateTime.UtcNow;
    private double _angle;
    private double _rpm = 1740;
    private bool _spinning;

    public FanR1()
    {
        SnapsToDevicePixels = false;
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _timer.Tick += (_, _) =>
        {
            var now = DateTime.UtcNow;
            double dt = Math.Clamp((now - _lastTick).TotalSeconds, 0, 0.25);
            _lastTick = now;
            if (!IsVisible) return;
            double degPerSec = DegreesPerSecond();
            if (degPerSec <= 0) return;
            _angle = (_angle + degPerSec * dt) % 360;
            InvalidateVisual();
        };
        Loaded += (_, _) => { _lastTick = DateTime.UtcNow; _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();
    }

    /// <summary>Обороты кулера. 0 — лопасти стоят.</summary>
    public double Rpm
    {
        get => _rpm;
        set { _rpm = Math.Max(0, value); }
    }

    /// <summary>Включить или остановить анимацию (например, когда страница не видна).</summary>
    public bool Spinning
    {
        get => _spinning;
        set
        {
            if (_spinning == value) return;
            _spinning = value;
            if (value) { _lastTick = DateTime.UtcNow; _timer.Start(); }
            else _timer.Stop();
        }
    }

    private double DegreesPerSecond()
    {
        if (!_spinning || _rpm <= 0) return 0;
        double secondsPerTurn = Math.Clamp(2100.0 / _rpm, 0.25, 3.2);
        return 360.0 / secondsPerTurn;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0) return;
        double k = size / 640.0;
        var center = new Point(320, 320);
        dc.PushTransform(new TranslateTransform((ActualWidth - size) / 2, (ActualHeight - size) / 2));
        dc.PushTransform(new ScaleTransform(k, k));

        // Обод: широкое кольцо с линейным градиентом, градиентная внешняя кромка, тени и дуги блика
        // (тот же порядок слоёв, что в HTML-референсе R1 «Чистый круг»).
        dc.DrawGeometry(null, new Pen(ShroudBrush, 42), FrameRing);
        dc.DrawGeometry(null, FrameEdgePen, FrameEdgeRing);
        dc.DrawGeometry(null, WellShadowPen, WellRing);
        dc.DrawGeometry(null, OuterShadowPen, OuterRing);
        dc.DrawGeometry(null, ArcHiPen, FrameArcHi);
        dc.DrawGeometry(null, ArcHi2Pen, FrameArcHi2);
        dc.DrawGeometry(null, ArcShadowPen, FrameArcShadow);

        // Лопасти: семь копий одной формы, каждая повёрнута на 360/7; вращается только ротор.
        // Внутри каждой лопасти — AO у втулки и мягкие блики по кромкам (trail/ridge/lead), обрезанные контуром.
        for (int i = 0; i < 7; i++)
        {
            dc.PushTransform(new RotateTransform(_angle + 12 + i * 360.0 / 7, 320, 320));
            dc.DrawGeometry(BladeBrush, null, Blade);
            dc.PushClip(Blade);
            dc.DrawEllipse(AoBrush, null, center, 172, 172);
            dc.DrawGeometry(null, TrailWidePen, Trail);
            dc.DrawGeometry(null, TrailMidPen, Trail);
            dc.DrawGeometry(null, TrailCorePen, Trail);
            dc.DrawGeometry(null, RidgeWidePen, Ridge);
            dc.DrawGeometry(null, RidgeCorePen, Ridge);
            dc.DrawGeometry(null, LeadWidePen, Lead);
            dc.DrawGeometry(null, LeadCorePen, Lead);
            dc.Pop();
            dc.DrawGeometry(null, BladeOutlinePen, Blade);
            dc.Pop();
        }

        // Втулка: тёмный круг с градиентом, блик по канту, кольца и янтарный поясок.
        dc.DrawGeometry(HubBrush, null, HubDisk);
        dc.DrawGeometry(HubLipBrush, null, HubDisk);
        dc.DrawGeometry(null, HubShadowPen, HubRing94);
        dc.DrawGeometry(null, HubLipPen, HubRing84);
        dc.DrawGeometry(null, HubAmberPen, HubRing88);

        dc.PushTransform(new TranslateTransform(320, 320));
        dc.DrawGeometry(EyeBrush, null, Eye);
        dc.DrawEllipse(IrisBrush, null, new Point(0, 0), 16, 16);
        dc.DrawGeometry(null, PulsePen, Pulse);
        dc.Pop();

        dc.Pop();
        dc.Pop();
    }

    private static Brush Freeze(Brush b) { b.Freeze(); return b; }
    private static Geometry FreezeGeometry(Geometry g) { g.Freeze(); return g; }

    private static Pen FreezePen(Color color, double thickness, bool round = false)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        var pen = new Pen(brush, thickness) { LineJoin = PenLineJoin.Round, StartLineCap = round ? PenLineCap.Round : PenLineCap.Flat, EndLineCap = round ? PenLineCap.Round : PenLineCap.Flat };
        pen.Freeze();
        return pen;
    }

    private static Pen FreezePen(Brush brush, double thickness, bool round = false)
    {
        var pen = new Pen(brush, thickness) { LineJoin = PenLineJoin.Round, StartLineCap = round ? PenLineCap.Round : PenLineCap.Flat, EndLineCap = round ? PenLineCap.Round : PenLineCap.Flat };
        pen.Freeze();
        return pen;
    }
}

/// <summary>
/// Мини-график Ember: ломаная с мягкой заливкой под линией. Используется в карточках оборудования
/// и в FPS-герое обзора. Пустые значения (пауза/нет данных) разрывают линию.
/// </summary>
public sealed class SparkChart : FrameworkElement
{
    private double[] _values = Array.Empty<double>();
    private Brush _stroke = Brushes.Orange;

    public bool Fill { get; set; }
    public bool FitToHeight { get; set; }
    public double MinValue { get; set; } = double.NaN;
    public double MaxValue { get; set; } = double.NaN;
    public Brush Stroke { get => _stroke; set { _stroke = value; InvalidateVisual(); } }
    public double Thickness { get; set; } = 1.8;

    public void SetValues(double[]? values)
    {
        _values = values ?? Array.Empty<double>();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 2 || h <= 2 || _values.Length < 2) return;
        double padT = Fill ? 4 : 3, padB = Fill ? 0 : 3;
        double min = double.IsNaN(MinValue) ? _values.Min() : MinValue;
        double max = double.IsNaN(MaxValue) ? _values.Max() : MaxValue;
        if (max - min < 1e-9) { max = min + 1; }
        double span = max - min;
        double plotH = h - padT - padB;

        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            bool started = false;
            double lastX = 0, lastY = 0;
            for (int i = 0; i < _values.Length; i++)
            {
                double v = _values[i];
                if (double.IsNaN(v) || double.IsInfinity(v)) { started = false; continue; }
                double x = w * i / (_values.Length - 1);
                double y = padT + plotH * (1 - (v - min) / span);
                if (!started) { g.BeginFigure(new Point(x, y), false, false); started = true; }
                else g.LineTo(new Point(x, y), true, true);
                lastX = x; lastY = y;
            }
            g.Close();
        }
        line.Freeze();

        if (Fill)
        {
            // Заливка под ломаной: полупрозрачный градиент в цвет линии.
            var sc = _stroke is SolidColorBrush sb ? sb.Color : Color.FromRgb(0xFF, 0xB1, 0x5C);
            var areaBrush = new LinearGradientBrush(new GradientStopCollection
            {
                new(Color.FromArgb(0x3A, sc.R, sc.G, sc.B), 0.0),
                new(Color.FromArgb(0x00, sc.R, sc.G, sc.B), 1.0),
            }, new Point(0, 0), new Point(0, 1));
            var figures = new List<(Point start, List<Point> pts)>();
            var cur = new List<Point>();
            for (int i = 0; i < _values.Length; i++)
            {
                double v = _values[i];
                if (double.IsNaN(v) || double.IsInfinity(v)) { if (cur.Count > 1) figures.Add((cur[0], cur)); cur = new List<Point>(); continue; }
                double x = w * i / (_values.Length - 1);
                double y = padT + plotH * (1 - (v - min) / span);
                cur.Add(new Point(x, y));
            }
            if (cur.Count > 1) figures.Add((cur[0], cur));
            foreach (var (start, pts) in figures)
            {
                var poly = new StreamGeometry();
                using (var g = poly.Open())
                {
                    g.BeginFigure(new Point(pts[0].X, h), true, true);
                    g.LineTo(pts[0], false, false);
                    for (int i = 1; i < pts.Count; i++) g.LineTo(pts[i], true, true);
                    g.LineTo(new Point(pts[^1].X, h), false, false);
                }
                poly.Freeze();
                dc.DrawGeometry(areaBrush, null, poly);
            }
        }

        var pen = new Pen(_stroke, Thickness) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawGeometry(null, pen, line);

        // Точка на конце линии — как в графиках Ember-макета.
        if (Fill && _values.Length > 0)
        {
            double lastV = _values[^1];
            if (!double.IsNaN(lastV) && !double.IsInfinity(lastV))
            {
                double x = w - 2, y = Math.Clamp(padT + plotH * (1 - (lastV - min) / span), padT, padT + plotH);
                var sc = _stroke is SolidColorBrush sb ? sb.Color : Color.FromRgb(0xFF, 0xB1, 0x5C);
                var halo = new SolidColorBrush(Color.FromArgb(0x38, sc.R, sc.G, sc.B));
                dc.DrawEllipse(halo, null, new Point(x, y), 7, 7);
                dc.DrawEllipse(_stroke, null, new Point(x, y), 3.2, 3.2);
            }
        }
    }
}
