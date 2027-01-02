using System.Globalization;
using System.Windows;
using System.Windows.Media;
using PulseEye.Services;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using FontWeight = System.Windows.FontWeight;
using FontWeights = System.Windows.FontWeights;

namespace PulseEye.Themes;

/// <summary>
/// Компактная строка в стиле HTML-макета: знак без названия, разделитель, плотные группы
/// показателей с иконками-плитками, часы-чип и кнопки. Адаптируется по ширине и высоте
/// (660×60, 400×40, 320×40), сохраняя масштабирование и кликабельные зоны кнопок.
/// </summary>
internal static class StudioCompact
{
    public static Rect? Toggle, Hide, Center, Battery;

    private static readonly Color CT = Painter.Col(45, 212, 191);
    private static readonly Color CB = Painter.Col(56, 189, 248);
    private static readonly Color CG = Painter.Col(52, 211, 153);

    private sealed class Metric
    {
        public string Kind = "";
        public string Main = "";
        public bool HasUnit;
        public string? Temp;
        public string Label = "";
        public Color Accent;
        public Color ValueColor;
        public Color TempColor;
        public double Width;
    }

    private sealed class Layout
    {
        public bool ShowBrand, ShowClock;
        public string Hint = "";
        public double HintX, HintFont;
        public double Base, Fit, Tile, IconGap, ValFont, UnitFont, TempFont, LabelFont, LabelTracking, LabelGap;
        public double Gap, Mark, ChipH, ChipFont, ClockX, ClockW, ClockIcon, ClockPad, ClockInnerGap;
        public double ContentLeft, ContentRight, MetricsTotal, MetricsStart, MetricGap;
        public List<Metric> Metrics = new();
        public Rect? HideRect, ToggleRect, CenterRect, BatteryRect, ClockRect;
    }

    private static string GpuMain(SensorSnapshot s) => s.GpuOk ? Fmt.N(Math.Round(s.GpuLoad)) : "—";
    private static string CpuMain(SensorSnapshot s) => s.CpuLoadOk ? Fmt.N(Math.Round(s.CpuLoad)) : "—";
    private static string FpsMain(SensorSnapshot s) => s.FpsOk ? Fmt.N(Math.Round(s.Fps)) : "—";
    private static string GpuTempText(SensorSnapshot s) => s.GpuTempOk ? Fmt.N(s.GpuTemp) : "—";
    private static string CpuTempText(SensorSnapshot s) => s.CpuTempC.HasValue ? Fmt.N(s.CpuTempC.Value) : "—";

    private static string DeviceLabel(WirelessBatteryInfo device) => Loc.T(device.DeviceKind switch
    {
        "keyboard" => "КЛАВИАТУРА",
        "headphones" => "НАУШНИКИ",
        "gamepad" => "ГЕЙМПАД",
        _ => "МЫШЬ",
    });

    private static double TextW(Painter p, string text, double size, FontWeight w, string fam)
        => p.MakeText(text, size, Painter.Br(Colors.White), w, fam).Width;

    private static double TrackedWidth(Painter p, string text, double size, FontWeight w, string fam, double tracking)
    {
        double total = 0;
        for (int i = 0; i < text.Length; i++)
            total += TextW(p, text[i].ToString(), size, w, fam) + (i > 0 ? tracking : 0);
        return total;
    }

    private static Color LabelInk(StudioLook k, Color accent)
        => k.Light ? Painter.Mix(accent, Colors.Black, 0.34) : Painter.Mix(accent, Colors.White, 0.16);

    private static Color TileInk(StudioLook k, Color accent)
        => k.Light ? Painter.Mix(accent, Colors.Black, 0.28) : Painter.Mix(accent, Colors.White, 0.12);

    private static double ClockW(Painter p, StudioLook k, double baseScale, double fit, double clockFont)
    {
        string clock = "00:00:00";
        double pad = Math.Max(5, 9 * baseScale * fit);
        double icon = Math.Max(9, 12 * baseScale * fit);
        double gap = Math.Max(3, 5 * baseScale * fit);
        double text = TextW(p, clock, clockFont, FontWeights.Medium, k.Num);
        return pad * 2 + icon + gap + text;
    }

    private static double ButtonSize(double baseScale, double fit)
        => Math.Clamp(24 * baseScale * fit, 16, 26);

    private static double OuterGap(double baseScale, double fit)
        => Math.Max(4, 8 * baseScale * fit);

    private static Layout? TryLayout(Painter p, StudioLook k, double w, double h, StudioLook _, SensorSnapshot s, AppSettings cfg,
        IReadOnlyList<WirelessBatteryInfo> batteries, int shown, int rotatingFirst, bool showTemps, bool withBrand, double fit, double baseScale)
    {
        double cy = h / 2;
        double padL = Math.Max(6, 12 * baseScale * fit);
        double padR = Math.Max(6, 10 * baseScale * fit);
        double bs = ButtonSize(baseScale, fit);
        double bgap = Math.Max(3, 4 * baseScale * fit);
        double gap = OuterGap(baseScale, fit);

        // Кнопки: справа налево — центр, батарея HID, свернуть/развернуть, скрыть.
        double bx = w - padR - bs;
        double by = cy - bs / 2;
        Rect center = new(bx, by, bs, bs);
        bx -= bs + bgap;
        Rect battery = new(bx, by, bs, bs);
        bx -= bs + bgap;
        Rect toggle = new(bx, by, bs, bs);
        Rect? hide = null;
        double buttonsLeft = toggle.X;
        if (cfg.HideTongueEnabled)
        {
            bx -= bs + bgap;
            hide = new Rect(bx, by, bs, bs);
            buttonsLeft = bx;
        }

        double rightLimit = buttonsLeft - Math.Max(3, gap * 0.8);

        double mark = Math.Max(14, 27 * baseScale * fit);
        double left = padL;
        double contentLeft = left;
        bool brand = withBrand;
        if (brand)
        {
            contentLeft = left + mark + gap + 1 + gap;
        }
        else
        {
            contentLeft = left;
        }

        double valFont = Math.Max(9.6, 14.5 * baseScale * fit);
        double unitFont = Math.Max(7.2, 9.0 * baseScale * fit);
        double tempFont = Math.Max(7.6, 9.5 * baseScale * fit);
        double labelFont = Math.Max(6.2, 8.0 * baseScale * fit);
        double tracking = labelFont * 0.10;
        double labelGap = Math.Max(2.4, 4.0 * baseScale * fit);
        double tile = Math.Max(14, 23 * baseScale * fit);
        double iconGap = Math.Max(4, 6 * baseScale * fit);

        double clockFont = Math.Max(9.0, 11.5 * baseScale * fit);
        double clockW = ClockW(p, k, baseScale, fit, clockFont);
        double chipH = Math.Clamp(28 * baseScale * Math.Max(0.82, fit), 20, 28);
        double clockIcon = Math.Max(9, 12 * baseScale * fit);
        double clockPad = Math.Max(5, 9 * baseScale * fit);
        double clockGap = Math.Max(3, 5 * baseScale * fit);
        bool showClock = cfg.ShowClock;
        double clockX = showClock ? rightLimit - clockW : rightLimit;
        double cursor = showClock ? clockX - gap : rightLimit;
        // Подсказка клик-сквозь: только на просторной полоске, чтобы не отнимать место
        // у показателей и не менять поведение адаптива на узких размерах.
        string hint = w >= 600 ? WidgetTheme.ClickThroughHint(cfg) : "";
        double hintFont = Math.Clamp(7.8 * baseScale * Math.Max(0.72, fit), 7.0, 8.2);
        double hintW = hint.Length == 0 ? 0 : TextW(p, hint, hintFont, FontWeights.Medium, "Segoe UI");
        double hintX = cursor - hintW;
        double contentRight = hintW > 0 ? hintX - gap : cursor;

        var metrics = new List<Metric>();
        double MetricsWidth(Metric m)
        {
            double mainW = TextW(p, MainText(m), valFont, FontWeights.SemiBold, k.Num);
            double tempW = 0;
            if (m.Temp != null)
                tempW = 3 + TextW(p, TempText(m)!, tempFont, FontWeights.SemiBold, k.Num);
            double labelW = TrackedWidth(p, m.Label.ToUpper(Loc.Culture), labelFont, FontWeights.Medium, "Segoe UI", tracking);
            return tile + iconGap + Math.Max(Math.Max(mainW + tempW, labelW), 1);
        }

        // FPS
        metrics.Add(new Metric
        {
            Kind = "speedo", Main = FpsMain(s), HasUnit = false, Temp = null, Label = "FPS",
            Accent = k.Tone(3), ValueColor = s.FpsOk ? k.Text : k.Dim, TempColor = k.Dim,
        });
        // GPU
        metrics.Add(new Metric
        {
            Kind = "chip", Main = GpuMain(s), HasUnit = s.GpuOk,
            Temp = showTemps ? GpuTempText(s) : null, Label = "GPU",
            Accent = k.Tone(0), ValueColor = s.GpuOk ? k.Text : k.Dim,
            TempColor = s.GpuTempOk ? Painter.TempColor(s.GpuTemp) : k.Dim,
        });
        // CPU
        metrics.Add(new Metric
        {
            Kind = "chip", Main = CpuMain(s), HasUnit = s.CpuLoadOk,
            Temp = showTemps ? CpuTempText(s) : null, Label = "CPU",
            Accent = k.Tone(1), ValueColor = s.CpuLoadOk ? k.Text : k.Dim,
            TempColor = s.CpuTempC.HasValue ? Painter.TempColor(s.CpuTempC.Value) : k.Dim,
        });
        // HID
        if (cfg.ShowHidBattery)
        {
            if (batteries.Count == 0)
            {
                metrics.Add(new Metric
                {
                    Kind = "hid", Main = "—", HasUnit = false, Temp = null, Label = "HID",
                    Accent = k.Tone(2), ValueColor = k.Dim, TempColor = k.Dim,
                });
            }
            else
            {
                for (int i = 0; i < shown && i < batteries.Count; i++)
                {
                    int index = shown >= batteries.Count ? i
                        : i == 0 ? 0
                        : 1 + (rotatingFirst + i - 1) % (batteries.Count - 1);
                    var device = batteries[index];
                    int pct = Math.Clamp(device.Percent ?? 0, 0, 100);
                    Color tone = k.Tone(2);
                    Color value = pct <= 15 ? k.Bad : pct <= 30 ? k.Warn : k.Text;
                    metrics.Add(new Metric
                    {
                        Kind = device.DeviceKind, Main = pct.ToString(CultureInfo.InvariantCulture), HasUnit = true, Temp = null,
                        Label = DeviceLabel(device), Accent = tone, ValueColor = value, TempColor = k.Dim,
                    });
                }
            }
        }

        double total = 0;
        foreach (var m in metrics)
        {
            m.Width = MetricsWidth(m);
            total += m.Width;
        }
        if (metrics.Count > 1) total += gap * (metrics.Count - 1);
        double available = contentRight - contentLeft;
        if (total > available + 0.5) return null;
        // Свободное место не копим одной дырой перед часами, а равномерно раздаём
        // промежуткам между показателями (и после последнего — до часов/подсказки).
        int gapCount = (brand ? 1 : 0) + Math.Max(0, metrics.Count - 1) + 1;
        double extra = gapCount > 0 ? Math.Max(0, available - total) / gapCount : 0;
        double metricsStart = contentLeft + (brand ? extra : 0);
        double metricGap = gap + extra;

        return new Layout
        {
            ShowBrand = brand, ShowClock = showClock, Hint = hint, HintX = hintX, HintFont = hintFont,
            Base = baseScale, Fit = fit, Tile = tile, IconGap = iconGap,
            ValFont = valFont, UnitFont = unitFont, TempFont = tempFont, LabelFont = labelFont, LabelTracking = tracking, LabelGap = labelGap,
            Gap = gap, Mark = mark, ChipH = chipH, ChipFont = clockFont, ClockX = clockX, ClockW = clockW,
            ClockIcon = clockIcon, ClockPad = clockPad, ClockInnerGap = clockGap, ContentLeft = contentLeft, ContentRight = contentRight,
            MetricsTotal = total, MetricsStart = metricsStart, MetricGap = metricGap,
            Metrics = metrics, HideRect = hide, ToggleRect = toggle, CenterRect = center, BatteryRect = battery,
            ClockRect = showClock ? new Rect(clockX, cy - chipH / 2, clockW, chipH) : null,
        };
    }

    private static Layout ChooseLayout(Painter p, StudioLook k, double w, double h, SensorSnapshot s, AppSettings cfg,
        IReadOnlyList<WirelessBatteryInfo> batteries)
    {
        double baseScale = Math.Clamp(h / 60.0, 0.66, 1.0);
        int rotatingFirst = batteries.Count > 1 ? (int)((Environment.TickCount64 / 4000) % (batteries.Count - 1)) : 0;
        int maxShown = batteries.Count > 0 ? Math.Min(3, batteries.Count) : (cfg.ShowHidBattery ? 1 : 0);
        int minShown = batteries.Count > 0 ? 1 : (cfg.ShowHidBattery ? 1 : 0);
        var fits = new[] { 1.0, 0.96, 0.92, 0.88, 0.84, 0.80, 0.76, 0.72, 0.68, 0.64, 0.60 };
        // Сначала сохраняем температуры CPU/GPU (важная часть и старой, и новой полоски),
        // и лишь если они физически не помещаются — отказываемся от них. Размер текста
        // важнее знака бренда: логотип пробуем только в том же масштабе, что и без него.
        if (w >= 600)
        {
            // Просторная полоска (включая эталонные 660×60) — как в HTML-макете: со знаком.
            foreach (bool temps in new[] { true, false })
            foreach (bool brandAttempt in new[] { true, false })
            for (int shown = maxShown; shown >= minShown; shown--)
            foreach (double fit in fits)
            {
                var lay = TryLayout(p, k, w, h, k, s, cfg, batteries, shown, rotatingFirst, temps, brandAttempt, fit, baseScale);
                if (lay != null) return lay;
            }
        }
        else
        {
            // Узкая полоска: знак пробуем только без потери размера текста; свободное
            // место раздаётся промежуткам, поэтому дыры перед часами не остаётся.
            foreach (bool temps in new[] { true, false })
            for (int shown = maxShown; shown >= minShown; shown--)
            foreach (double fit in fits)
            foreach (bool brandAttempt in new[] { true, false })
            {
                var lay = TryLayout(p, k, w, h, k, s, cfg, batteries, shown, rotatingFirst, temps, brandAttempt, fit, baseScale);
                if (lay != null) return lay;
            }
        }
        // Крайний случай: ничего не поместилось — оставляем каркас с часами и кнопками.
        var fallback = TryLayout(p, k, w, h, k, s, cfg, Array.Empty<WirelessBatteryInfo>(), 0, 0, false, false, 0.60, baseScale);
        return fallback ?? new Layout
        {
            ShowBrand = false, ShowClock = false, Base = baseScale, Fit = 0.6, Tile = 14, IconGap = 4,
            ValFont = 9.6, UnitFont = 7.2, TempFont = 7.6, LabelFont = 6.2, LabelTracking = 0.6, LabelGap = 2.4,
            Gap = 4, Mark = 14, ChipH = 20, ChipFont = 9, ClockX = w - 14, ClockW = 0, ClockIcon = 9, ClockPad = 5, ClockInnerGap = 3,
            ContentLeft = 6, ContentRight = w - 76, MetricsStart = 6, MetricGap = 4, ToggleRect = null, CenterRect = null,
        };
    }

    public static void Render(Painter p, double w, double h, SensorSnapshot s, AppSettings cfg, StudioLook k)
    {
        Toggle = null; Hide = null; Center = null; Battery = null;
        StudioDraw.Backdrop(p, k, w, h, cfg);

        var batteries = cfg.ShowHidBattery
            ? s.WirelessBatteries.Where(b => b.ReportsLevel)
                .OrderByDescending(b => string.Equals(b.DeviceKind, "mouse", StringComparison.OrdinalIgnoreCase))
                .Take(3).ToList()
            : new List<WirelessBatteryInfo>();
        var lay = ChooseLayout(p, k, w, h, s, cfg, batteries);
        Toggle = lay.ToggleRect; Hide = lay.HideRect; Center = lay.CenterRect; Battery = lay.BatteryRect;

        double cy = h / 2;
        double gap = lay.Gap;

        // Знак и разделитель (как в HTML-макете, без крупного названия).
        if (lay.ShowBrand)
        {
            double left = Math.Max(6, 12 * lay.Base * lay.Fit);
            BrandMark.Draw(p, left, cy - lay.Mark / 2, lay.Mark, BrandPalette.For(k));
            double sx = left + lay.Mark + gap + 0.5;
            double sh = Math.Min(h - 16, 26 * lay.Base * lay.Fit);
            p.Dc.DrawLine(Painter.Stroke(Painter.Br(StudioDraw.A(k.Text, k.Light ? (byte)34 : (byte)22)), 1),
                new Point(sx, cy - sh / 2), new Point(sx, cy + sh / 2));
        }

        // Метрики.
        double x = lay.MetricsStart;
        foreach (var m in lay.Metrics)
        {
            DrawMetric(p, k, x, cy, lay, m);
            x += m.Width + lay.MetricGap;
        }

        // Подсказка клик-сквозь на просторной полоске.
        if (lay.Hint.Length > 0)
        {
            p.DrawText(lay.Hint, lay.HintX, cy - lay.HintFont * 0.68, lay.HintFont,
                Painter.Br(StudioDraw.A(k.Muted, 215)), FontWeights.Medium, "Segoe UI", 220);
        }

        // Часы-чип.
        if (lay.ShowClock && lay.ClockRect is Rect clock)
        {
            Color sky = k.Tone(2);
            Color bg = StudioDraw.A(sky, k.Light ? (byte)22 : (byte)16);
            Color border = StudioDraw.A(sky, k.Light ? (byte)70 : (byte)48);
            p.RoundRect(Painter.Br(bg), Painter.Br(border), 1, clock.X, clock.Y, clock.Width, clock.Height, clock.Height * 0.32);
            double baseScale = lay.Base;
            Color ink = k.Light ? Painter.Mix(sky, Colors.Black, 0.38) : Painter.Mix(sky, Colors.White, 0.32);
            var pen = Painter.Stroke(Painter.Br(StudioDraw.A(ink, (byte)215)), 1.05);
            double ix = clock.X + lay.ClockPad + lay.ClockIcon / 2;
            double iy = clock.Y + clock.Height / 2;
            double ir = lay.ClockIcon * 0.40;
            p.Dc.DrawEllipse(null, pen, new Point(ix, iy), ir, ir);
            p.Dc.DrawLine(pen, new Point(ix, iy), new Point(ix, iy - ir * 0.62));
            p.Dc.DrawLine(pen, new Point(ix, iy), new Point(ix + ir * 0.48, iy + ir * 0.18));
            string clockText = s.Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            double tx = clock.X + lay.ClockPad + lay.ClockIcon + lay.ClockInnerGap;
            p.DrawText(clockText, tx, iy - lay.ChipFont * 0.68, lay.ChipFont, Painter.Br(ink),
                FontWeights.Medium, k.Num, clock.Width - (tx - clock.X) - lay.ClockPad);
        }

        // Кнопки окна.
        double bs = lay.ToggleRect?.Width ?? ButtonSize(lay.Base, lay.Fit);
        if (lay.CenterRect is Rect c)
            StudioDraw.DrawButton(p, c.X, c.Y, bs, k.Accent, k.Accent2, k.Light, StudioGlyph.Center, k.Flavor);
        if (lay.BatteryRect is Rect b)
            StudioDraw.DrawButton(p, b.X, b.Y, bs, k.Accent2, k.Accent, k.Light, StudioGlyph.Battery, k.Flavor, cfg.ShowHidBattery);
        if (lay.ToggleRect is Rect t)
            StudioDraw.DrawButton(p, t.X, t.Y, bs, k.Accent2, k.Accent, k.Light, StudioGlyph.Down, k.Flavor);
        if (lay.HideRect is Rect hd)
            StudioDraw.DrawButton(p, hd.X, hd.Y, bs, k.Accent, k.Accent2, k.Light, StudioGlyph.Hide, k.Flavor);
    }

    private static void DrawMetric(Painter p, StudioLook k, double x, double cy, Layout lay, Metric m)
    {
        double tile = lay.Tile;
        DrawTile(p, k, x, cy - tile / 2, tile, m.Kind, m.Accent);
        double textX = x + tile + lay.IconGap;
        double valueTop;
        double labelTop;
        double blockH = lay.ValFont + lay.LabelGap + lay.LabelFont;
        valueTop = cy - blockH / 2;
        labelTop = valueTop + lay.ValFont + lay.LabelGap;
        double mainW = p.DrawText(MainText(m), textX, valueTop, lay.ValFont, Painter.Br(m.ValueColor),
            FontWeights.SemiBold, k.Num, 200);
        double vx = textX + mainW;
        if (m.Temp != null)
        {
            var tempInk = m.TempColor;
            p.DrawText(TempText(m)!, vx + 3, valueTop + 0.3, lay.TempFont, Painter.Br(tempInk),
                FontWeights.SemiBold, k.Num, 80);
        }
        Color labelColor = k.Light ? Painter.Mix(k.Muted, k.Text, 0.25) : StudioDraw.A(k.Muted, 235);
        StudioDraw.Tracked(p, m.Label.ToUpper(Loc.Culture), textX + 0.3, labelTop, lay.LabelFont, labelColor,
            FontWeights.Medium, "Segoe UI", lay.LabelTracking);
    }

    private static string MainText(Metric m) => m.Main + (m.HasUnit ? "%" : "");

    private static string? TempText(Metric m)
        => m.Temp == null ? null : m.Temp == "—" ? "—" : m.Temp + "°";

    private static void DrawTile(Painter p, StudioLook k, double x, double y, double tile, string kind, Color accent)
    {
        double cy = y + tile / 2;
        double cx = x + tile / 2;
        Color fill = StudioDraw.A(accent, k.Light ? (byte)24 : (byte)30);
        Color line = StudioDraw.A(accent, k.Light ? (byte)74 : (byte)68);
        p.RoundRect(Painter.Br(fill), Painter.Br(line), 1, x, y, tile, tile, tile * 0.30);
        Color ink = TileInk(k, accent);
        var pen = Painter.Stroke(Painter.Br(ink), Math.Max(1.25, tile * 0.062));
        if (kind == "speedo")
        {
            double r = tile * 0.235;
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(new Point(cx - r, cy + r * 0.42), false, false);
                g.ArcTo(new Point(cx + r, cy + r * 0.42), new Size(r * 1.03, r * 1.03), 0, true, SweepDirection.Clockwise, true, true);
            }
            geo.Freeze();
            p.Dc.DrawGeometry(null, pen, geo);
            p.Dc.DrawLine(pen, new Point(cx, cy + r * 0.26), new Point(cx + r * 0.55, cy - r * 0.42));
        }
        else if (kind == "chip")
        {
            double s = tile * 0.36;
            var rp = new RectangleGeometry(new Rect(cx - s / 2, cy - s / 2, s, s), tile * 0.06, tile * 0.06);
            p.Dc.DrawGeometry(null, pen, rp);
            double i = s * 0.38;
            p.RoundRect(Painter.Br(ink), null, 0, cx - i / 2, cy - i / 2, i, i, tile * 0.03);
            double off = s / 2, step = s / 4, pinLen = tile * 0.075;
            for (int j = 0; j < 3; j++)
            {
                double d = -off + j * step;
                p.Dc.DrawLine(pen, new Point(cx + d, cy - off), new Point(cx + d, cy - off - pinLen));
                p.Dc.DrawLine(pen, new Point(cx + d, cy + off), new Point(cx + d, cy + off + pinLen));
                p.Dc.DrawLine(pen, new Point(cx - off, cy + d), new Point(cx - off - pinLen, cy + d));
                p.Dc.DrawLine(pen, new Point(cx + off, cy + d), new Point(cx + off + pinLen, cy + d));
            }
        }
        else if (kind is "mouse" or "keyboard" or "headphones" or "gamepad")
        {
            StudioDraw.DrawDeviceIcon(p, kind, ink, cx, cy + 0.3);
        }
        else if (kind == "hid")
        {
            double bw = tile * 0.50, bh = tile * 0.28;
            double r = Math.Max(1, tile * 0.05);
            p.Dc.DrawRoundedRectangle(null, pen, new Rect(cx - bw / 2, cy - bh / 2, bw - r, bh), r, r);
            p.Dc.DrawRoundedRectangle(Painter.Br(ink), null, new Rect(cx - bw / 2 + bw - r + 1.2, cy - bh * 0.22, r, bh * 0.44), r * 0.4, r * 0.4);
            double fillW = Math.Max(tile * 0.07, (bw - r - tile * 0.14) * 0.78);
            p.Dc.DrawRoundedRectangle(Painter.Br(ink), null, new Rect(cx - bw / 2 + tile * 0.07, cy - bh / 2 + tile * 0.06, fillW, bh - tile * 0.12), r * 0.6, r * 0.6);
        }
    }
}
