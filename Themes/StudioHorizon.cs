using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Brush = System.Windows.Media.Brush;
using Point = System.Windows.Point;
using FontWeight = System.Windows.FontWeight;
using FontWeights = System.Windows.FontWeights;

namespace PulseEye.Themes;

internal enum HorizonPanelKind { GpuLoad, GpuTemp, GpuHotspot, CpuLoad, CpuTemp, CpuCores, RamUsage, RamSpeed, Fps, GpuMemory, GpuPower, Storage, Board, Network, Ping }

/// <summary>
/// Horizon нового поколения: адаптивный аналоговый пульт. В отличие от старых фиксированных
/// 960 пикселей, каждая плитка рисуется под фактический размер сети, занимая всю площадь окна.
/// При сильном сжатии по высоте включается плотная плиточная сводка.
/// </summary>
internal sealed class StudioHorizonTheme : WidgetTheme
{
    private readonly HorizonPalette _pal;
    private readonly StudioLook _k;
    private Rect? _toggle, _hide, _center, _battery;
    private static readonly (StudioCardKind K, int Bit)[] NoBits = Array.Empty<(StudioCardKind, int)>();

    public StudioHorizonTheme(HorizonPalette p)
    {
        _pal = p;
        _k = StudioLook.From(p);
    }
    public override string Id => _pal.Id;
    public override string Name => _pal.Name;
    public override string Description => _pal.Description;
    public override double Width => 960;
    public override Color PreviewTop => _pal.BgTop;
    public override Color PreviewBottom => _pal.BgBottom;
    public override Color PreviewAccent => _pal.Teal;
    public override double PreviewCornerRadius => 18;
    internal override StudioLook? Look => _k;
    public override Color GripColor => Color.FromArgb(165, 203, 213, 225);
    public override Rect? ToggleButtonBounds(SensorSnapshot s, AppSettings cfg, double ppd) => _toggle;
    public override Rect? HideButtonBounds(SensorSnapshot s, AppSettings cfg, double ppd) => _hide;
    public override Rect? CenterButtonBounds(SensorSnapshot s, AppSettings cfg, double ppd) => _center;
    public override Rect? BatteryButtonBounds(SensorSnapshot s, AppSettings cfg, double ppd) => _battery;

    private static bool On(AppSettings cfg, MetricKind k) => cfg.IsEnabled(k);
    private int Priority(AppSettings cfg, params MetricKind[] kinds)
    {
        int best = int.MaxValue;
        foreach (var k in kinds)
            if (On(cfg, k) && cfg.MetricOrderIndex.TryGetValue(k.ToString(), out int i)) best = Math.Min(best, i);
        return best;
    }

    private List<(HorizonPanelKind Kind, int Priority)> Panels(SensorSnapshot s, AppSettings cfg)
    {
        var list = new List<(HorizonPanelKind, int)>();
        void Add(HorizonPanelKind kind, params MetricKind[] kinds)
        {
            bool any = kinds.Any(k => On(cfg, k));
            if (any) list.Add((kind, Priority(cfg, kinds)));
        }
        Add(HorizonPanelKind.GpuLoad, MetricKind.GpuLoad);
        Add(HorizonPanelKind.GpuTemp, MetricKind.GpuTemp);
        Add(HorizonPanelKind.GpuHotspot, MetricKind.GpuHotspot);
        Add(HorizonPanelKind.GpuMemory, MetricKind.GpuMemory);
        Add(HorizonPanelKind.GpuPower, MetricKind.GpuPower);
        Add(HorizonPanelKind.CpuLoad, MetricKind.CpuLoad);
        Add(HorizonPanelKind.CpuTemp, MetricKind.CpuTemp);
        Add(HorizonPanelKind.CpuCores, MetricKind.CpuCores);
        Add(HorizonPanelKind.RamUsage, MetricKind.RamUsage);
        Add(HorizonPanelKind.RamSpeed, MetricKind.RamSpeed);
        Add(HorizonPanelKind.Fps, MetricKind.Fps);
        Add(HorizonPanelKind.Storage, MetricKind.SsdTemp, MetricKind.SsdLoad);
        Add(HorizonPanelKind.Board, MetricKind.MoboTemp);
        Add(HorizonPanelKind.Network, MetricKind.Network);
        Add(HorizonPanelKind.Ping, MetricKind.Ping);
        return list.OrderBy(x => x.Item2).ThenBy(x => (int)x.Item1).ToList();
    }

    public override double Measure(SensorSnapshot s, AppSettings cfg)
    {
        if (cfg.Compact) return CompactHeight;
        int n = Panels(s, cfg).Count;
        if (n == 0) return 101 + (StudioDraw.HasHeaderTail(s, cfg) ? 24 : 0);
        int rows = n <= 5 ? 1 : n <= 12 ? 2 : 3;
        double tileH = rows == 3 ? 150 : 168;
        return StudioDraw.ExpandedMeasure(rows * tileH + (rows - 1) * 8, s, cfg);
    }

    private bool FindLayout(int n, double aw, double ah, out int cols, out int rows, out double gap)
    {
        cols = 1; rows = 1; gap = 8;
        if (n <= 0 || aw < 80 || ah < 80) return false;
        double best = -1;
        for (int r = 1; r <= Math.Min(n, 5); r++)
        {
            int c = (int)Math.Ceiling(n / (double)r);
            double g = Math.Clamp(Math.Min(aw, ah) * 0.018, 5.5, 10);
            double cw = (aw - g * (c - 1)) / c;
            double ch = (ah - g * (r - 1)) / r;
            // Стрелочные плитки остаются работоспособными и на небольших размерах;
            // плотный режим оставлен для действительно низких окон.
            if (cw < 96 || ch < 92) continue;
            double aspect = cw / ch;
            double ideal = 1.12;
            double distortion = Math.Abs(Math.Log(aspect / ideal));
            double score = Math.Min(cw, ch * 1.25) / (1.0 + distortion) / Math.Pow((double)c * r / n, 0.18);
            // При равном качестве предпочитаем меньше пустых мест в последнем ряду.
            score /= 1.0 + ((c * r - n) / (double)n) * 0.25;
            if (score > best) { best = score; cols = c; rows = r; gap = g; }
        }
        return best > 0;
    }

    public override void Render(DrawingContext dc, double width, double height, SensorSnapshot s, AppSettings cfg, double ppd)
    {
        var p = new Painter(dc, ppd);
        if (cfg.Compact)
        {
            StudioCompact.Render(p, width, height, s, cfg, _k);
            _toggle = StudioCompact.Toggle;
            _hide = StudioCompact.Hide;
            _center = StudioCompact.Center;
            _battery = StudioCompact.Battery;
            return;
        }
        StudioDraw.Backdrop(p, _k, width, height, cfg);
        var hd = StudioDraw.Header(p, _k, width, height, s, cfg);
        _toggle = hd.Toggle; _hide = hd.Hide; _center = hd.Center;
        _battery = null;
        var panels = Panels(s, cfg);
        double aw = width - 2 * hd.Pad, ah = height - hd.ContentTop - hd.Bottom;
        double x0 = hd.Pad, y0 = hd.ContentTop;
        if (aw < 40 || ah < 24) return;
        if (panels.Count == 0)
        {
            p.DrawTextCenteredIn("Нет выбранных показателей", width / 2, y0 + ah / 2, 11, Painter.Br(_k.Muted), FontWeights.SemiBold, "Segoe UI", Math.Max(20, aw));
            return;
        }
        if (!FindLayout(panels.Count, aw, ah, out int cols, out int rows, out double gap))
        {
            StudioDense.Render(p, _k, x0, y0, aw, ah, s, cfg);
            return;
        }
        double baseCw = (aw - gap * (cols - 1)) / cols;
        double rh = (ah - gap * (rows - 1)) / rows;
        for (int r = 0; r < rows; r++)
        {
            int start = r * cols;
            int count = Math.Clamp(panels.Count - start, 0, cols);
            if (count <= 0) break;
            double cw = (aw - gap * (count - 1)) / count;
            double y = y0 + r * (rh + gap);
            for (int c = 0; c < count; c++)
            {
                var card = new Rect(x0 + c * (cw + gap), y, cw, rh);
                DrawPanel(p, card, panels[start + c].Kind, s, cfg);
            }
        }
    }

    // Те же цвета по смыслу, что и у карточек вертикального дизайна:
    // 0 — ГП, 1 — ЦП, 2 — ОЗУ, 3 — FPS, 4 — накопители, 5 — плата/доп.
    private int ToneSlot(HorizonPanelKind kind) => kind switch
    {
        HorizonPanelKind.GpuLoad or HorizonPanelKind.GpuTemp or HorizonPanelKind.GpuHotspot
            or HorizonPanelKind.GpuMemory or HorizonPanelKind.GpuPower => 0,
        HorizonPanelKind.CpuLoad or HorizonPanelKind.CpuTemp or HorizonPanelKind.CpuCores => 1,
        HorizonPanelKind.RamUsage or HorizonPanelKind.RamSpeed => 2,
        HorizonPanelKind.Fps or HorizonPanelKind.Ping => 3,
        HorizonPanelKind.Storage => 4,
        _ => 5,
    };
    private Color Accent(HorizonPanelKind kind) => kind == HorizonPanelKind.Network ? _k.NetAccent() : _k.Tone(ToneSlot(kind));
    private Color Accent2(HorizonPanelKind kind) => Painter.Mix(Accent(kind), _k.Text, _k.Light ? 0.05 : 0.35);
    private string PanelTitle(HorizonPanelKind kind) => Loc.T(kind switch
    {
        HorizonPanelKind.GpuLoad => "ЗАГРУЗКА GPU",
        HorizonPanelKind.GpuTemp => "ТЕМПЕРАТУРА GPU",
        HorizonPanelKind.GpuHotspot => "GPU HOTSPOT",
        HorizonPanelKind.CpuLoad => "ЗАГРУЗКА CPU",
        HorizonPanelKind.CpuTemp => "ТЕМП. CPU",
        HorizonPanelKind.CpuCores => "ЗАГРУЗКА ПО ЯДРАМ",
        HorizonPanelKind.RamUsage => "ЗАНЯТО ОЗУ",
        HorizonPanelKind.RamSpeed => "СКОРОСТЬ ОЗУ",
        HorizonPanelKind.Fps => "FPS В ИГРЕ",
        HorizonPanelKind.GpuMemory => "ВИДЕОПАМЯТЬ",
        HorizonPanelKind.GpuPower => "ПИТАНИЕ GPU",
        HorizonPanelKind.Storage => "НАКОПИТЕЛИ · SSD",
        HorizonPanelKind.Network => "СЕТЬ · МБИТ/С",
        HorizonPanelKind.Ping => "ПИНГ · СЕТЬ",
        _ => "ТЕМП. ПЛАТЫ",
    });
    private static string MemoryText(double used, double total) => total > 0 ? Loc.Format("{0} / {1} ГБ", Fmt.N(used, "0.0"), Fmt.N(total, "0.0")) : "—";

    /// <summary>Пояснение в правом углу широкой плитки — на одной строке с заголовком.</summary>
    private static string PanelNote(HorizonPanelKind kind, SensorSnapshot s, AppSettings cfg) => kind switch
    {
        HorizonPanelKind.CpuCores when s.CpuCores.Length > 0 => Loc.Format("{0} ПОТОКОВ · %", s.CpuCores.Length),
        HorizonPanelKind.Storage when cfg.IsEnabled(MetricKind.SsdLoad) && cfg.IsEnabled(MetricKind.SsdTemp) => Loc.T("АКТИВНОСТЬ И ТЕМПЕРАТУРА"),
        _ => "",
    };

    private void DrawPanel(Painter p, Rect card, HorizonPanelKind kind, SensorSnapshot s, AppSettings cfg)
    {
        var accent = Accent(kind);
        var accent2 = Accent2(kind);
        StudioDraw.Card(p, _k, card.X, card.Y, card.Width, card.Height, accent, Math.Min(16, Math.Min(card.Width, card.Height) * 0.10), kind is HorizonPanelKind.GpuLoad or HorizonPanelKind.CpuLoad);
        double pad = Math.Clamp(card.Width * 0.07, 8, 14);
        double topPad = Math.Clamp(card.Height * 0.065, 7, 11);
        double labelSize = Math.Clamp(card.Width * 0.047, 7.2, 8.8);
        double left = card.X + pad, right = card.Right - pad;
        // Фирменная подпись аналогового пульта: цветная риска + разреженный заголовок.
        p.RoundRect(Painter.Br(StudioDraw.A(accent, 235)), null, 0, left, card.Y + topPad + 1, 3, labelSize + 1.5, 1.5);
        string title = PanelTitle(kind);
        double titleMax = card.Width - 2 * pad - 14;
        // Длинный перевод сначала мельчает и только потом обрезается многоточием.
        double titleSize = StudioDraw.FitSize(p, title, titleMax, labelSize, 6.2, FontWeights.Bold, "Segoe UI");
        double titleW = p.DrawText(title, left + 8, card.Y + topPad + (labelSize - titleSize) * 0.66, titleSize, Painter.Br(Painter.Mix(accent, _k.Muted, 0.56)), FontWeights.Bold, "Segoe UI", titleMax);
        string note = right - left >= 300 ? PanelNote(kind, s, cfg) : "";
        double noteMax = right - left - 8 - titleW - 14;
        if (note.Length > 0 && noteMax >= 60)
            p.DrawTextRight(note, right, card.Y + topPad, Math.Clamp(labelSize * 0.9, 6.6, 8.0), Painter.Br(_k.Dim), FontWeights.SemiBold, "Segoe UI", noteMax);
        double labelBottom = card.Y + topPad + labelSize + 4;
        double bottom = card.Bottom - topPad;
        switch (kind)
        {
            case HorizonPanelKind.GpuLoad:
                DrawGaugeTile(p, card, left, right, labelBottom, bottom, s.GpuOk ? s.GpuLoad / 100.0 : 0, s.GpuOk ? Fmt.N(Math.Round(s.GpuLoad)) + "%" : "—", s.GpuOk ? _k.Text : _k.Dim, accent, accent2, "", labelSize, s.GpuOk);
                break;
            case HorizonPanelKind.GpuTemp:
                DrawGaugeTile(p, card, left, right, labelBottom, bottom, s.GpuTempOk ? TempFraction(s.GpuTemp) : 0, s.GpuTempOk ? Temperature(s.GpuTemp) : "—", s.GpuTempOk ? Painter.TempColor(s.GpuTemp) : _k.Dim, s.GpuTempOk ? Painter.Mix(_pal.Amber, _pal.Pink, Fmt.Clamp01((s.GpuTemp - 55) / 35.0)) : _k.Dim, _pal.Amber, s.GpuOk && !s.GpuTempOk ? Loc.T("датчик недоступен") : "", labelSize, s.GpuTempOk);
                break;
            case HorizonPanelKind.GpuHotspot:
                bool okH = s.GpuHotspotC.HasValue;
                double ht = s.GpuHotspotC ?? 0;
                DrawGaugeTile(p, card, left, right, labelBottom, bottom, okH ? TempFraction(ht) : 0, okH ? Temperature(ht) : "—", okH ? Painter.TempColor(ht) : _k.Dim, okH ? Painter.Mix(_pal.Amber, _pal.Pink, Fmt.Clamp01((ht - 65) / 35.0)) : _k.Dim, _pal.Pink, okH ? "" : Loc.T("датчик недоступен"), labelSize, okH);
                break;
            case HorizonPanelKind.CpuLoad:
                DrawGaugeTile(p, card, left, right, labelBottom, bottom, s.CpuLoadOk ? s.CpuLoad / 100.0 : 0, s.CpuLoadOk ? Fmt.N(Math.Round(s.CpuLoad)) + "%" : "—", s.CpuLoadOk ? _k.Text : _k.Dim, accent, accent2, s.CpuLoadOk ? "" : Loc.T("датчик недоступен"), labelSize, s.CpuLoadOk);
                break;
            case HorizonPanelKind.CpuTemp:
                bool okC = s.CpuTempC.HasValue;
                double ct = s.CpuTempC ?? 0;
                DrawGaugeTile(p, card, left, right, labelBottom, bottom, okC ? TempFraction(ct) : 0, okC ? Temperature(ct) : "—", okC ? Painter.TempColor(ct) : _k.Dim, okC ? Painter.Mix(_pal.Sky, _pal.Pink, Fmt.Clamp01((ct - 50) / 35.0)) : _k.Dim, _pal.Pink, okC ? "" : Loc.T(s.CpuTempStatus), labelSize, okC);
                break;
            case HorizonPanelKind.RamUsage:
                bool okR = s.RamTotalGb > 0;
                DrawGaugeTile(p, card, left, right, labelBottom, bottom, okR ? s.RamLoadPercent / 100.0 : 0, okR ? Fmt.N(Math.Round(s.RamLoadPercent)) + "%" : "—", okR ? _k.Text : _k.Dim, accent, accent2, okR ? MemoryText(s.RamUsedGb, s.RamTotalGb) : Loc.T("датчик недоступен"), labelSize, okR);
                break;
            case HorizonPanelKind.Board:
                bool okB = s.BoardTempC.HasValue;
                double bt = s.BoardTempC ?? 0;
                DrawGaugeTile(p, card, left, right, labelBottom, bottom, okB ? TempFraction(bt) : 0, okB ? Temperature(bt) : "—", okB ? Painter.TempColor(bt) : _k.Dim, okB ? Painter.Mix(_pal.Violet, _pal.Pink, Fmt.Clamp01((bt - 40) / 40.0)) : _k.Dim, _pal.Pink, okB ? "" : Loc.T(s.BoardStatus), labelSize, okB);
                break;
            case HorizonPanelKind.GpuMemory:
                bool okM = s.GpuMemTotalMb > 0;
                double fracM = okM ? Fmt.Clamp01(s.GpuMemUsedMb / s.GpuMemTotalMb) : 0;
                DrawGaugeTile(p, card, left, right, labelBottom, bottom, fracM, okM ? Fmt.N(fracM * 100) + "%" : "—", okM ? _k.Text : _k.Dim, accent, accent2, okM ? MemoryText(s.GpuMemUsedMb / 1024.0, s.GpuMemTotalMb / 1024.0) : "", labelSize, okM);
                break;
            case HorizonPanelKind.CpuCores:
                DrawCores(p, card, left, right, labelBottom, bottom, s.CpuCores, accent, accent2, labelSize);
                break;
            case HorizonPanelKind.RamSpeed:
                DrawSpeed(p, left, right, labelBottom, bottom, s, accent, accent2, labelSize);
                break;
            case HorizonPanelKind.Fps:
                DrawFps(p, card, left, right, labelBottom, bottom, s, accent, accent2, labelSize);
                break;
            case HorizonPanelKind.GpuPower:
                DrawPower(p, left, right, labelBottom, bottom, s, accent, accent2, labelSize);
                break;
            case HorizonPanelKind.Storage:
                DrawStorage(p, card, left, right, labelBottom, bottom, s, cfg, accent, accent2, labelSize);
                break;
            case HorizonPanelKind.Network:
                DrawNetworkTile(p, left, right, labelBottom, bottom, s, accent, accent2, labelSize);
                break;
            case HorizonPanelKind.Ping:
                DrawPingTile(p, left, right, labelBottom, bottom, s, accent, accent2, labelSize);
                break;
        }
    }

    private static string Temperature(double v) => Fmt.N(v) + "°C";
    private static double TempFraction(double t) => Fmt.Clamp01((t - 30) / (95 - 30));

    private static StreamGeometry Arc(double cx, double cy, double r, double startDeg, double sweepDeg)
    {
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            double a0 = startDeg * Math.PI / 180.0, a1 = (startDeg + sweepDeg) * Math.PI / 180.0;
            var p0 = new Point(cx + r * Math.Cos(a0), cy + r * Math.Sin(a0));
            var p1 = new Point(cx + r * Math.Cos(a1), cy + r * Math.Sin(a1));
            g.BeginFigure(p0, false, false);
            g.ArcTo(p1, new Size(r, r), 0, sweepDeg > 180, SweepDirection.Clockwise, true, true);
        }
        geo.Freeze();
        return geo;
    }
    private static Pen RoundPen(Brush b, double w)
    {
        var pen = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }
    private static Pen FlatPen(Brush b, double w)
    {
        var pen = new Pen(b, w) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat, LineJoin = PenLineJoin.Miter };
        pen.Freeze();
        return pen;
    }

    private void DrawGaugeTile(Painter p, Rect card, double left, double right, double top, double bottom, double fraction, string value, Color valueColor, Color accent, Color accent2, string caption, double labelSize, bool available = true)
    {
        fraction = Fmt.Clamp01(fraction);
        double w = right - left, h = bottom - top;
        bool cap = !string.IsNullOrWhiteSpace(caption);
        double capSize = Math.Clamp(labelSize * 0.94, 6.8, 8.4);
        if (w < 30 || h < 40) return;
        double cx = left + w / 2;
        double radius = Math.Min(w / 2 - 8, h / 2 - 6);
        radius = Math.Min(radius, 96);
        if (radius < 13) return;
        double cy = top + h / 2 + 1;
        const double start = 150, sweep = 240;
        var flavor = _k.Flavor;
        double th = flavor switch
        {
            StudioFlavor.Obsidian => Math.Clamp(radius * 0.070, 2.0, 5.4),
            StudioFlavor.Paper => Math.Clamp(radius * 0.095, 2.4, 6.4),
            StudioFlavor.Neon => Math.Clamp(radius * 0.128, 2.8, 8.2),
            StudioFlavor.Ember => Math.Clamp(radius * 0.105, 2.6, 7.2),
            _ => Math.Clamp(radius * 0.115, 2.6, 7.6),
        };
        Pen ArcPen(Brush b, double width) => flavor == StudioFlavor.Obsidian ? FlatPen(b, width) : RoundPen(b, width);
        // Дорожка и мягкое свечение.
        Color track = Painter.Mix(_pal.Dim, _pal.BgTop, _k.Light ? 0.0 : 0.25);
        byte trackA = flavor switch
        {
            StudioFlavor.Obsidian => 70,
            StudioFlavor.Neon => 104,
            StudioFlavor.Paper => 62,
            StudioFlavor.Ember => 72,
            _ => 82,
        };
        p.Dc.DrawGeometry(null, ArcPen(Painter.Br(StudioDraw.A(track, trackA)), th), Arc(cx, cy, radius, start, sweep));
        if (flavor == StudioFlavor.Paper)
        {
            // Печатная шкала: тонкая внутренняя линия-эхо под цветной дугой.
            p.Dc.DrawGeometry(null, RoundPen(Painter.Br(StudioDraw.A(accent, 42)), 1), Arc(cx, cy, radius - th * 0.95, start, sweep));
        }
        if (flavor == StudioFlavor.Obsidian)
        {
            // Приборный сектор: короткие квадратные засечки по внешнему ободу.
            for (int i = 0; i <= 12; i++)
            {
                double a = (start + sweep * i / 12.0) * Math.PI / 180.0;
                double r1 = radius - th * 1.25, r2 = radius - th * 0.35;
                p.Dc.DrawLine(FlatPen(Painter.Br(StudioDraw.A(accent, (byte)(i % 3 == 0 ? 150 : 70))), i % 3 == 0 ? 1.4 : 0.9),
                    new Point(cx + r1 * Math.Cos(a), cy + r1 * Math.Sin(a)), new Point(cx + r2 * Math.Cos(a), cy + r2 * Math.Sin(a)));
            }
        }
        if (fraction > 0.004)
        {
            double sw = sweep * fraction;
            var arc = Arc(cx, cy, radius, start, sw);
            if (flavor == StudioFlavor.Neon)
            {
                p.Dc.DrawGeometry(null, RoundPen(Painter.Br(StudioDraw.A(accent, 56)), th * 3.2), arc);
                p.Dc.DrawGeometry(null, RoundPen(StudioDraw.Gradient(accent, accent2, 0), th), arc);
                p.Dc.DrawGeometry(null, RoundPen(Painter.Br(StudioDraw.A(Colors.White, 130)), th * 0.24), Arc(cx, cy, radius + th * 0.2, start, sw));
            }
            else if (flavor == StudioFlavor.Obsidian)
            {
                p.Dc.DrawGeometry(null, FlatPen(Painter.Br(StudioDraw.A(accent, 36)), th * 1.9), Arc(cx, cy, radius + th * 1.2, start, sw));
                p.Dc.DrawGeometry(null, FlatPen(StudioDraw.Gradient(accent, accent2, 0), th), arc);
            }
            else if (flavor == StudioFlavor.Paper)
            {
                p.Dc.DrawGeometry(null, RoundPen(Painter.Br(StudioDraw.A(accent, 26)), th * 2.1), arc);
                p.Dc.DrawGeometry(null, RoundPen(StudioDraw.Gradient(accent, accent2, 0), th), arc);
                double ea = (start + sw) * Math.PI / 180.0;
                var end = new Point(cx + radius * Math.Cos(ea), cy + radius * Math.Sin(ea));
                p.Dc.DrawEllipse(Painter.Br(Colors.White), Painter.Stroke(Painter.Br(_k.Light ? Painter.Mix(accent, Colors.Black, 0.2) : accent), 1.2), end, th * 0.62, th * 0.62);
            }
            else if (flavor == StudioFlavor.Ember)
            {
                p.Dc.DrawGeometry(null, RoundPen(Painter.Br(StudioDraw.A(accent, 32)), th * 2.3), arc);
                p.Dc.DrawGeometry(null, RoundPen(StudioDraw.Gradient(accent, accent2, 0), th), arc);
            }
            else
            {
                p.Dc.DrawGeometry(null, ArcPen(Painter.Br(StudioDraw.A(accent, (byte)(flavor == StudioFlavor.Midnight ? 44 : 36))), th * 2.6), arc);
                p.Dc.DrawGeometry(null, ArcPen(StudioDraw.Gradient(accent, accent2, 0), th), arc);
            }
        }
        // Деления по внешней дуге.
        if (radius >= 30)
        {
            bool sparse = flavor == StudioFlavor.Neon || flavor == StudioFlavor.Paper;
            var tick = flavor == StudioFlavor.Obsidian
                ? FlatPen(Painter.Br(StudioDraw.A(Painter.Mix(_pal.Muted, accent, 0.2), 140)), 1)
                : Painter.Stroke(Painter.Br(StudioDraw.A(Painter.Mix(_pal.Muted, accent, 0.35), (byte)(flavor == StudioFlavor.Neon ? 190 : 150))), Math.Max(0.9, radius * 0.014));
            int tickCount = flavor == StudioFlavor.Obsidian ? 12 : 10;
            for (int i = 0; i <= tickCount; i++)
            {
                bool major = i % (tickCount / 2) == 0;
                if (sparse && !major && i % 2 != 0) continue;
                double a = (start + sweep * i / (double)tickCount) * Math.PI / 180.0;
                double r1 = radius + th * 1.0 + 2.0;
                double r2 = r1 + (major ? 4.0 : 2.4) * (flavor == StudioFlavor.Neon ? 1.25 : 1.0);
                p.Dc.DrawLine(tick, new Point(cx + r1 * Math.Cos(a), cy + r1 * Math.Sin(a)), new Point(cx + r2 * Math.Cos(a), cy + r2 * Math.Sin(a)));
            }
        }
        // При отсутствии датчика не рисуем стрелку, чтобы не показывать ложное положение.
        if (available)
        {
            double ang = (start + sweep * fraction) * Math.PI / 180.0;
            var tip = new Point(cx + radius * 0.82 * Math.Cos(ang), cy + radius * 0.82 * Math.Sin(ang));
            if (flavor == StudioFlavor.Obsidian)
            {
                // Строгая стрелка-риска без светящегося хаба.
                p.Dc.DrawLine(FlatPen(Painter.Br(StudioDraw.A(Colors.White, 210)), Math.Max(1.3, radius * 0.032)), new Point(cx, cy), tip);
                p.RoundRect(Painter.Br(Painter.Mix(_pal.DeepHub, _pal.BgTop, 0.15)), Painter.Br(Painter.Mix(accent, _k.Text, 0.4)),
                    1, cx - radius * 0.10, cy - radius * 0.10, radius * 0.20, radius * 0.20, 1.5);
                p.RoundRect(Painter.Br(accent), null, 0, cx - radius * 0.035, cy - radius * 0.035, radius * 0.07, radius * 0.07, 1);
            }
            else if (flavor == StudioFlavor.Paper)
            {
                // Тонкая чернильная стрелка с полым наконечником.
                Color ink = _k.Light ? Painter.Mix(accent, Colors.Black, 0.45) : Painter.Mix(accent, Colors.White, 0.35);
                double nr = Math.Max(1.1, radius * 0.026);
                p.Dc.DrawLine(RoundPen(Painter.Br(ink), Math.Max(1.3, radius * 0.038)), new Point(cx, cy), tip);
                p.Dc.DrawEllipse(Painter.Br(_k.BgTop), Painter.Stroke(Painter.Br(ink), 1.4), tip, nr, nr);
                p.Dc.DrawEllipse(Painter.Br(ink), null, new Point(cx, cy), Math.Max(2.0, radius * 0.11), Math.Max(2.0, radius * 0.11));
                p.Dc.DrawEllipse(Painter.Br(Colors.White), null, new Point(cx, cy), Math.Max(0.8, radius * 0.045), Math.Max(0.8, radius * 0.045));
            }
            else if (flavor == StudioFlavor.Neon)
            {
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(StudioDraw.A(accent, 120)), Math.Max(3.2, radius * 0.085)), new Point(cx, cy), tip);
                p.Dc.DrawLine(RoundPen(Painter.Br(Painter.Mix(accent, Colors.White, 0.7)), Math.Max(1.8, radius * 0.05)), new Point(cx, cy), tip);
                p.Dc.DrawEllipse(Painter.Br(StudioDraw.A(accent, 70)), null, new Point(cx, cy), radius * 0.25, radius * 0.25);
                p.Dc.DrawEllipse(Painter.Br(Painter.Mix(_pal.DeepHub, _pal.BgTop, 0.15)), Painter.Stroke(Painter.Br(Painter.Mix(accent, Colors.White, 0.25)), Math.Max(1.5, radius * 0.045)), new Point(cx, cy), radius * 0.16, radius * 0.16);
                p.Dc.DrawEllipse(Painter.Br(Colors.White), null, new Point(cx, cy), Math.Max(1.6, radius * 0.06), Math.Max(1.6, radius * 0.06));
            }
            else if (flavor == StudioFlavor.Ember)
            {
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(StudioDraw.A(Colors.Black, 110)), Math.Max(2.2, radius * 0.055) + 1.4), new Point(cx, cy), tip);
                p.Dc.DrawLine(RoundPen(Painter.Br(Painter.Mix(accent, Colors.White, 0.42)), Math.Max(1.7, radius * 0.05)), new Point(cx, cy), tip);
                p.Dc.DrawEllipse(Painter.Br(Painter.Col(28, 19, 12)), Painter.Stroke(Painter.Br(accent), Math.Max(1.4, radius * 0.04)), new Point(cx, cy), radius * 0.17, radius * 0.17);
                p.Dc.DrawEllipse(Painter.Br(accent), null, new Point(cx, cy), Math.Max(1.6, radius * 0.07), Math.Max(1.6, radius * 0.07));
                var dia = new StreamGeometry();
                using (var gh = dia.Open())
                {
                    gh.BeginFigure(tip, true, true);
                    double nx = Math.Cos(ang + Math.PI / 2), ny = Math.Sin(ang + Math.PI / 2);
                    double bx = cx + radius * 0.70 * Math.Cos(ang), by = cy + radius * 0.70 * Math.Sin(ang);
                    double wd = Math.Max(2.0, radius * 0.055);
                    gh.LineTo(new Point(bx + nx * wd, by + ny * wd), false, false);
                    gh.LineTo(new Point(bx - nx * wd, by - ny * wd), false, false);
                }
                dia.Freeze();
                p.Dc.DrawGeometry(Painter.Br(Painter.Mix(accent, Colors.White, 0.15)), null, dia);
            }
            else
            {
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(StudioDraw.A(Colors.Black, 95)), Math.Max(2.2, radius * 0.055) + 1.4), new Point(cx, cy), tip);
                p.Dc.DrawLine(RoundPen(Painter.Br(_k.Light ? Painter.Mix(accent, Colors.Black, 0.3) : Painter.Mix(accent, Colors.White, 0.55)), Math.Max(1.7, radius * 0.05)), new Point(cx, cy), tip);
                p.Dc.DrawEllipse(Painter.Br(Painter.Mix(_pal.DeepHub, _pal.BgTop, 0.2)), Painter.Stroke(Painter.Br(accent), Math.Max(1.2, radius * 0.035)), new Point(cx, cy), radius * 0.17, radius * 0.17);
                p.Dc.DrawEllipse(Painter.Br(_k.Text), null, new Point(cx, cy), Math.Max(1.6, radius * 0.065), Math.Max(1.6, radius * 0.065));
            }
        }
        // Крупное значение в нижнем раскрытии дуги.
        double valSize = Math.Clamp(radius * 0.39, 14.5, 29);
        double vy = cy + radius * 0.54;
        p.DrawTextInkCentered(value, cx, vy, valSize, Painter.Br(valueColor), FontWeights.Bold, "Bahnschrift", null, null, Math.Max(20, w - 6));
        // Пояснение (объём памяти или причина отсутствия датчика) — под крупным значением.
        if (cap)
            p.DrawTextCenteredIn(caption, cx, bottom - capSize * 0.62, capSize, Painter.Br(_k.Muted), FontWeights.SemiBold, "Segoe UI", Math.Max(16, w - 4));
    }

    private void DrawCores(Painter p, Rect card, double left, double right, double top, double bottom, double[] cores, Color accent, Color accent2, double labelSize)
    {
        double w = right - left, h = bottom - top;
        if (cores.Length == 0)
        {
            double fs = Math.Clamp(h * 0.36, 21, 42);
            p.DrawTextInkCentered("—", left + w / 2, top + h * 0.5 - fs * 0.9, fs, Painter.Br(_k.Dim), FontWeights.SemiBold, "Bahnschrift");
            p.DrawTextCenteredIn(Loc.T("датчик недоступен"), left + w / 2, bottom - 10, Math.Clamp(labelSize * 0.94, 6.8, 8.4), Painter.Br(_k.Muted), FontWeights.SemiBold, "Segoe UI", Math.Max(16, w - 4));
            return;
        }
        int n = cores.Length;
        // Ниже этой высоты ряда цифры попадают на шкалы следующего ряда.
        const double numberRow = 21;
        int cols = w >= 250 ? 8 : 4;
        while (cols < 16 && h / Math.Ceiling(n / (double)cols) < numberRow && w / (cols * 2) >= 15) cols *= 2;
        int rows = (int)Math.Ceiling(n / (double)cols);
        double cw = w / cols, ch = h / rows;
        double r = Math.Min(cw * 0.29, ch * 0.32);
        r = Math.Min(r, 24);
        const double start = 150, sweep = 240;
        for (int i = 0; i < n; i++)
        {
            int c = i % cols, row = i / cols;
            double cx = left + (c + 0.5) * cw;
            double cy = top + row * ch + ch * 0.43;
            double v = Fmt.Clamp01(cores[i] / 100.0);
            double th = Math.Clamp(r * 0.17, 1.5, 3.6);
            p.Dc.DrawGeometry(null, RoundPen(Painter.Br(StudioDraw.A(_pal.Dim, 100)), th), Arc(cx, cy, r, start, sweep));
            Color col = v >= 0.85 ? _pal.Amber : v >= 0.6 ? Painter.Mix(accent, _pal.Amber, 0.45) : accent;
            if (v > 0.005)
                p.Dc.DrawGeometry(null, RoundPen(Painter.Br(col), th), Arc(cx, cy, r, start, Math.Max(1.5, sweep * v)));
            double a = (start + sweep * v) * Math.PI / 180.0;
            p.Dc.DrawLine(RoundPen(Painter.Br(Painter.Mix(col, Colors.White, 0.55)), Math.Max(1.0, r * 0.10)), new Point(cx, cy), new Point(cx + r * 0.68 * Math.Cos(a), cy + r * 0.68 * Math.Sin(a)));
            p.Dc.DrawEllipse(Painter.Br(Painter.Mix(_pal.DeepHub, _pal.BgTop, 0.25)), Painter.Stroke(Painter.Br(col), Math.Max(0.8, r * 0.075)), new Point(cx, cy), Math.Max(1.2, r * 0.16), Math.Max(1.2, r * 0.16));
            if (ch < numberRow) continue;
            double fs = Math.Clamp(ch * 0.205, 6.2, 9.8);
            p.DrawTextCenteredIn(Fmt.N(Math.Round(cores[i])), cx, cy + r + fs * 0.76, fs, Painter.Br(v >= 0.85 ? _pal.Amber : _pal.Ink), FontWeights.SemiBold, "Bahnschrift");
        }
    }

    private void DrawSpeed(Painter p, double left, double right, double top, double bottom, SensorSnapshot s, Color accent, Color accent2, double labelSize)
    {
        double w = right - left, h = bottom - top;
        if (h < 20) return;
        string number = s.RamSpeedText.Replace(" MT/s", "", StringComparison.OrdinalIgnoreCase).Trim();
        bool has = !string.IsNullOrWhiteSpace(number) && number != "—";
        double fs = Math.Clamp(h * 0.37, 21, 42);
        fs = StudioDraw.FitSize(p, has ? number : "—", w * 0.68, fs, 15, FontWeights.SemiBold, "Bahnschrift");
        double cy = top + h * 0.40;
        double valW = p.DrawText(has ? number : "—", left, cy - fs * 0.62, fs, Painter.Br(has ? _k.Text : _k.Dim), FontWeights.SemiBold, "Bahnschrift", w);
        if (has && w - valW > 42)
            p.DrawText("MT/s", left + valW + 6, cy - 2 + fs * 0.12, Math.Clamp(fs * 0.26, 8.5, 11.0), Painter.Br(Painter.Mix(accent, _k.Text, 0.35)), FontWeights.SemiBold, "Segoe UI", w - valW - 8);
        string cfgLine = s.RamConfigText;
        if (!string.IsNullOrWhiteSpace(cfgLine) && h >= 64)
        {
            double sy = Math.Min(bottom - 12, cy + fs * 0.56);
            // Тонкая градиентная линия-подчёркивание и характеристика модулей.
            p.RoundRect(StudioDraw.Gradient(accent, accent2, 0), null, 0, left, sy - 6, Math.Min(w, 46), 2.4, 1.2);
            p.DrawText(cfgLine, left, sy, Math.Clamp(fs * 0.25, 8.4, 10.0), Painter.Br(_k.Muted), FontWeights.SemiBold, "Segoe UI", w);
        }
    }

    private void DrawPower(Painter p, double left, double right, double top, double bottom, SensorSnapshot s, Color accent, Color accent2, double labelSize)
    {
        double w = right - left, h = bottom - top;
        if (w < 30 || h < 34) return;
        bool ok = s.GpuOk && s.GpuPowerW > 0;
        double fs = Math.Clamp(h * 0.36, 21, 42);
        fs = StudioDraw.FitSize(p, ok ? Fmt.N(Math.Round(s.GpuPowerW)) : "—", w * 0.72, fs, 15, FontWeights.SemiBold, "Bahnschrift");
        double cy = top + h * 0.40;
        double num = p.DrawText(ok ? Fmt.N(Math.Round(s.GpuPowerW)) : "—", left, cy - fs * 0.66, fs, Painter.Br(ok ? _k.Text : _k.Dim), FontWeights.SemiBold, "Bahnschrift", w);
        if (ok)
            p.DrawText(Loc.T("Вт"), left + num + 6, cy - fs * 0.18, Math.Clamp(fs * 0.32, 9, 12), Painter.Br(accent), FontWeights.SemiBold, "Segoe UI", Math.Max(12, w - num - 8));
        if (h >= 72)
        {
            double fy = cy + fs * 0.24 + 14; // низ цифр ≈ cy + 0.24·fs, полоса начинается на 10.5 выше fy
            p.RoundRect(StudioDraw.Gradient(accent, accent2, 0), null, 0, left, fy - 9, Math.Max(0, w), 3.4, 1.7);
            if (ok)
            {
                double frac = Fmt.Clamp01(s.GpuPowerW / 200.0);
                p.RoundRect(Painter.Br(_k.Light ? Painter.Mix(_pal.Amber, Colors.Black, 0.1) : Painter.Mix(accent, Colors.White, 0.35)), null, 0, left, fy - 10.5, Math.Max(4, w * frac), 5.5, 2.7);
            }
        }
    }

    private void DrawFps(Painter p, Rect card, double left, double right, double top, double bottom, SensorSnapshot s, Color accent, Color accent2, double labelSize)
    {
        double w = right - left, h = bottom - top;
        if (w < 30 || h < 44) return;
        bool ok = s.FpsOk && s.Fps > 0;
        string number = ok ? Fmt.N(Math.Round(s.Fps)) : "—";
        double fs = Math.Clamp(h * 0.46, 26, 60);
        string suffix = "FPS";
        double suffixFs = Math.Clamp(fs * 0.28, 9.5, 14);
        double sw = p.MakeText(suffix, suffixFs, Painter.Br(_k.Muted), FontWeights.SemiBold, "Segoe UI").Width;
        double maxNum = Math.Max(30, w - (ok ? sw + 8 : 0));
        fs = StudioDraw.FitSize(p, number, maxNum, fs, 17, FontWeights.Bold, "Bahnschrift");
        double blockW = p.MakeText(number, fs, Painter.Br(_k.Text), FontWeights.Bold, "Bahnschrift").Width + (ok ? sw + 7 : 0);
        double x = left + Math.Max(0, (w - blockW) / 2);
        double cy = top + h * 0.37;
        var brush = StudioDraw.Gradient(ok ? Painter.Mix(accent, _k.Text, _k.Light ? 0.05 : 0.35) : _k.Dim, ok ? Painter.Mix(accent2, _k.Text, _k.Light ? 0.05 : 0.2) : _k.Dim, 90);
        var typeface = new Typeface(new FontFamily("Bahnschrift"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var ft = new FormattedText(number, Loc.Culture, FlowDirection.LeftToRight, typeface, fs, brush, p.Ppd);
        p.Dc.DrawText(ft, new Point(x, cy - fs * 0.66));
        if (ok)
            p.DrawText(suffix, x + ft.Width + 6, cy - fs * 0.10, suffixFs, Painter.Br(accent), FontWeights.Bold, "Segoe UI", w);
        if (h >= 78)
        {
            string caption = ok ? s.FpsLabel : Loc.T(s.FpsStatus);
            double bs = Math.Clamp(w * 0.038, 8.2, 10.2);
            double bh = Math.Clamp(h * 0.115, 18, 23);
            p.DrawCaptionBadge(caption, left + w / 2, Math.Min(bottom - bh / 2 - 2, cy + fs * 0.56), bs, ok ? accent : _k.Dim, _k.Light, FontWeights.SemiBold, "Segoe UI", ok ? s.FpsAppIcon : null, w, bh);
        }
    }

    private void DrawStorage(Painter p, Rect card, double left, double right, double top, double bottom, SensorSnapshot s, AppSettings cfg, Color accent, Color accent2, double labelSize)
    {
        double w = right - left, h = bottom - top;
        bool showTemp = cfg.IsEnabled(MetricKind.SsdTemp), showLoad = cfg.IsEnabled(MetricKind.SsdLoad);
        var disks = s.Disks.Where(d => cfg.IsDiskVisible(d.Index)).ToList();
        if (h < 12) return;
        if (disks.Count == 0)
        {
            p.DrawText(Loc.T("Накопители не найдены"), left, top + Math.Max(0, h / 2 - 7), 9, Painter.Br(_k.Dim), FontWeights.SemiBold, "Segoe UI", w);
            return;
        }
        double rowH = Math.Min(h / disks.Count, 38);
        double total = rowH * disks.Count;
        double y0 = top + Math.Max(0, (h - total) / 2);
        for (int i = 0; i < disks.Count; i++)
        {
            var d = disks[i];
            double y = y0 + i * rowH;
            double mid = y + rowH / 2;
            double badge = Math.Clamp(rowH * 0.68, 16, 24);
            Color dc = i % 3 == 0 ? accent : i % 3 == 1 ? Painter.Mix(accent, accent2, 0.45) : accent2;
            if (i % 3 == 1) dc = _k.Light ? Painter.Mix(accent, Painter.Col(80, 120, 220), 0.45) : Painter.Mix(accent, _pal.Violet, 0.55);
            p.RoundRect(Painter.Br(StudioDraw.A(dc, _k.Light ? (byte)44 : (byte)40)), Painter.Br(StudioDraw.A(dc, 150)), 0.9, left, mid - badge / 2, badge, badge, badge * 0.28);
            p.DrawTextCenteredIn((d.Letter ?? "").ToUpperInvariant(), left + badge / 2, mid + 0.3, Math.Clamp(badge * 0.52, 7.5, 11), Painter.Br(_k.Light ? Painter.Mix(dc, Colors.Black, 0.45) : Painter.Mix(dc, Colors.White, 0.58)), FontWeights.Bold, "Segoe UI");
            double x = left + badge + 7;
            double avail = right - x;
            double tempCol = !showTemp ? 0 : w >= 175 ? 36 : 29;
            double pctCol = !showLoad ? 0 : w >= 215 ? 33 : 26;
            double modelW = !showLoad ? avail - tempCol - 5 : w >= 270 ? Math.Min(105, avail * 0.36) : (w >= 205 ? Math.Min(74, avail * 0.27) : 0);
            if (modelW > 14)
            {
                string model = string.IsNullOrWhiteSpace(d.ShortModel) ? d.Model : d.ShortModel;
                p.DrawText(model, x, mid - 6.3, Math.Clamp(rowH * 0.27, 7.4, 9.1), Painter.Br(_k.Text), FontWeights.SemiBold, "Segoe UI", modelW - 5);
                x += modelW;
            }
            double tempRight = right;
            if (tempCol > 0)
            {
                bool hasTemp = d.TempC.HasValue;
                string tmp = hasTemp ? Temperature(d.TempC!.Value) : Loc.T("н/д");
                p.DrawTextRight(tmp, tempRight, mid - 6.0, Math.Clamp(rowH * 0.25, 7.2, 8.8), Painter.Br(hasTemp ? Painter.TempColor(d.TempC!.Value) : _k.Dim), FontWeights.SemiBold, "Segoe UI", tempCol);
                tempRight -= tempCol + 5;
            }
            double pctLeft = tempRight;
            if (pctCol > 0)
            {
                bool hasLoad = d.ActivityPercent.HasValue;
                string pct = hasLoad ? Fmt.N(Math.Round(d.ActivityPercent!.Value)) + "%" : "—";
                p.DrawTextRight(pct, tempRight, mid - 6.0, Math.Clamp(rowH * 0.25, 7.2, 8.8), Painter.Br(hasLoad ? _k.Text : _k.Dim), FontWeights.SemiBold, "Segoe UI", pctCol);
                pctLeft -= pctCol + 4;
            }
            double barW = pctLeft - x;
            if (showLoad && barW >= 7)
            {
                double bh = Math.Clamp(rowH * 0.16, 2.8, 4.6);
                double frac = d.ActivityPercent.HasValue ? Fmt.Clamp01(d.ActivityPercent.Value / 100.0) : 0;
                StudioDraw.Bar(p, x, mid - bh / 2, barW, bh, frac, dc, Painter.Mix(dc, Colors.White, 0.35), StudioDraw.A(_pal.Dim, _k.Light ? (byte)90 : (byte)92));
            }
        }
    }

    private void DrawNetworkTile(Painter p, double left, double right, double top, double bottom, SensorSnapshot s, Color accent, Color accent2, double labelSize)
    {
        double w = right - left, h = bottom - top;
        if (w < 30 || h < 34) return;
        double fs = Math.Clamp(h * 0.28, 15, 28);
        string dl = s.NetOk ? $"↓ {Fmt.N(s.NetDownMbps, s.NetDownMbps >= 100 ? "0" : "0.0")}" : "—";
        string ul = "↑ " + Loc.Format("{0} Мбит/с", s.NetOk ? Fmt.N(s.NetUpMbps, s.NetUpMbps >= 100 ? "0" : "0.0") : "—");
        p.DrawText(dl, left, top + h * 0.12, fs, Painter.Br(s.NetOk ? _k.Text : _k.Dim), FontWeights.Bold, "Bahnschrift", w);
        p.DrawText(ul, left, top + h * 0.50, Math.Clamp(fs * 0.65, 10, 16), Painter.Br(accent), FontWeights.SemiBold, "Bahnschrift", w);
        if (!string.IsNullOrWhiteSpace(s.NetAdapterName) && h >= 66)
            p.DrawText(s.NetAdapterName, left, bottom - 13, 8.2, Painter.Br(_k.Muted), FontWeights.SemiBold, "Segoe UI", w);
    }

    private void DrawPingTile(Painter p, double left, double right, double top, double bottom, SensorSnapshot s, Color accent, Color accent2, double labelSize)
    {
        double w = right - left, h = bottom - top;
        if (w < 30 || h < 34) return;
        bool ok = s.PingOk && s.PingMs.HasValue;
        double fs = Math.Clamp(h * 0.36, 18, 36);
        Color col = !ok ? _k.Dim : (s.PacketLossPercent >= 3 || s.PingMs!.Value >= 120 ? _k.Bad : s.PingMs.Value >= 65 ? _k.Warn : _k.Good);
        string val = ok ? Fmt.N(Math.Round(s.PingMs!.Value)) : "—";
        double nw = p.DrawText(val, left, top + h * 0.14, fs, Painter.Br(col), FontWeights.Bold, "Bahnschrift", w);
        if (ok) p.DrawText(Loc.T("мс"), left + nw + 5, top + h * 0.14 + fs * 0.42, Math.Clamp(fs * 0.32, 9, 13), Painter.Br(_k.Muted), FontWeights.SemiBold, "Segoe UI");
        string sub = ok
            ? Loc.Format("±{0} мс · потери {1}%", Fmt.N(s.JitterMs ?? 0, "0.0"), Fmt.N(s.PacketLossPercent, "0.#"))
            : s.PingHost;
        p.DrawText(sub, left, bottom - 14, 8.4, Painter.Br(_k.Muted), FontWeights.SemiBold, "Segoe UI", w);
    }
}
