using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Brush = System.Windows.Media.Brush;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using FontWeight = System.Windows.FontWeight;
using FontWeights = System.Windows.FontWeights;

namespace PulseEye.Themes;

internal enum StudioCardKind { Gpu, Cpu, Ram, Fps, Storage, Board, Network }

/// <summary>
/// Вертикальные карточки виджета в стиле Ember: крупная строка показателя, цветная
/// смысловая точка у заголовка, тонкая шкала и компактная нижняя строка деталей.
/// Раскладка работает в фактическом размере окна; при нехватке высоты включается
/// плотная плиточная сводка.
/// </summary>
internal sealed class StudioCardTheme : WidgetTheme
{
    private const double NaturalWidth = 344;
    private const double RowGap = 6;
    private readonly ThemeSpec _spec;
    private readonly StudioLook _k;
    private Rect? _toggle, _hide, _center, _battery;

    public StudioCardTheme(ThemeSpec spec)
    {
        _spec = spec;
        _k = StudioLook.From(spec);
    }

    public override string Id => _spec.Id;
    public override string Name => _spec.Name;
    public override string Description => _spec.Description;
    public override double Width => NaturalWidth;
    public override Color PreviewTop => _spec.BgTop;
    public override Color PreviewBottom => _spec.BgBottom;
    public override Color PreviewAccent => _spec.Accent;
    public override double PreviewCornerRadius => _spec.Radius;
    internal override StudioLook? Look => _k;
    public override Color GripColor => _spec.Light ? Color.FromArgb(175, 100, 116, 139) : Color.FromArgb(165, 203, 213, 225);
    public override Rect? ToggleButtonBounds(SensorSnapshot s, AppSettings cfg, double ppd) => _toggle;
    public override Rect? HideButtonBounds(SensorSnapshot s, AppSettings cfg, double ppd) => _hide;
    public override Rect? CenterButtonBounds(SensorSnapshot s, AppSettings cfg, double ppd) => _center;
    public override Rect? BatteryButtonBounds(SensorSnapshot s, AppSettings cfg, double ppd) => _battery;

    private sealed record Group(StudioCardKind Kind, double NaturalHeight, int Priority, int Flags);

    private static bool On(AppSettings cfg, MetricKind k) => cfg.IsEnabled(k);

    private sealed class Plan
    {
        public List<Group> Groups = new();
    }

    private Plan Build(SensorSnapshot s, AppSettings cfg)
    {
        int PriorityFor(params MetricKind[] kinds)
        {
            int best = int.MaxValue;
            foreach (var k in kinds)
            {
                if (!cfg.IsEnabled(k)) continue;
                if (cfg.MetricOrderIndex.TryGetValue(k.ToString(), out int idx)) best = Math.Min(best, idx);
            }
            return best;
        }
        int Bits(params (MetricKind K, int Bit)[] items)
        {
            int bits = 0;
            foreach (var (mk, b) in items) if (On(cfg, mk)) bits |= b;
            return bits;
        }

        var plan = new Plan();
        // Флаги: младшие биты — основные показатели группы, старшие — детали.
        bool gMain = On(cfg, MetricKind.GpuLoad) || On(cfg, MetricKind.GpuTemp);
        bool gExtra = On(cfg, MetricKind.GpuMemory) || On(cfg, MetricKind.GpuPower) || On(cfg, MetricKind.GpuHotspot);
        if (gMain || gExtra)
        {
            int bits = Bits((MetricKind.GpuLoad, 1), (MetricKind.GpuTemp, 2), (MetricKind.GpuMemory, 4), (MetricKind.GpuPower, 8), (MetricKind.GpuHotspot, 16));
            double h = gMain && gExtra ? 102 : gMain ? 78 : 74;
            plan.Groups.Add(new Group(StudioCardKind.Gpu, h, PriorityFor(MetricKind.GpuLoad, MetricKind.GpuTemp, MetricKind.GpuHotspot, MetricKind.GpuMemory, MetricKind.GpuPower), bits));
        }

        bool cMain = On(cfg, MetricKind.CpuLoad) || On(cfg, MetricKind.CpuTemp);
        bool cCores = On(cfg, MetricKind.CpuCores);
        if (cMain || cCores)
        {
            int bits = Bits((MetricKind.CpuLoad, 1), (MetricKind.CpuTemp, 2), (MetricKind.CpuCores, 4));
            double h = cMain && cCores ? 140 : cMain ? 78 : 94;
            plan.Groups.Add(new Group(StudioCardKind.Cpu, h, PriorityFor(MetricKind.CpuLoad, MetricKind.CpuTemp, MetricKind.CpuCores), bits));
        }

        bool rUse = On(cfg, MetricKind.RamUsage), rSpeed = On(cfg, MetricKind.RamSpeed);
        if (rUse || rSpeed)
        {
            int bits = Bits((MetricKind.RamUsage, 1), (MetricKind.RamSpeed, 2));
            double h = rUse && rSpeed ? 98 : rUse ? 78 : 72;
            plan.Groups.Add(new Group(StudioCardKind.Ram, h, PriorityFor(MetricKind.RamUsage, MetricKind.RamSpeed), bits));
        }

        if (On(cfg, MetricKind.Fps))
            plan.Groups.Add(new Group(StudioCardKind.Fps, 92, PriorityFor(MetricKind.Fps), 1));

        bool sTemp = On(cfg, MetricKind.SsdTemp), sLoad = On(cfg, MetricKind.SsdLoad);
        if (sTemp || sLoad)
        {
            int disks = s.Disks.Count(d => cfg.IsDiskVisible(d.Index));
            double h = 31 + 27 * Math.Max(1, disks);
            plan.Groups.Add(new Group(StudioCardKind.Storage, Math.Min(170, h), PriorityFor(MetricKind.SsdTemp, MetricKind.SsdLoad), Bits((MetricKind.SsdTemp, 1), (MetricKind.SsdLoad, 2))));
        }

        if (On(cfg, MetricKind.MoboTemp))
            plan.Groups.Add(new Group(StudioCardKind.Board, 64, PriorityFor(MetricKind.MoboTemp), 1));

        bool nNet = On(cfg, MetricKind.Network), nPing = On(cfg, MetricKind.Ping);
        if (nNet || nPing)
            plan.Groups.Add(new Group(StudioCardKind.Network, nNet && nPing ? 96 : nNet ? 76 : 84, PriorityFor(MetricKind.Network, MetricKind.Ping), Bits((MetricKind.Network, 1), (MetricKind.Ping, 2))));
        return plan;
    }

    public override double Measure(SensorSnapshot s, AppSettings cfg)
    {
        if (cfg.Compact) return CompactHeight;
        var groups = Build(s, cfg).Groups.OrderBy(g => g.Priority).ThenBy(g => (int)g.Kind).ToList();
        double sum = groups.Sum(g => g.NaturalHeight) + RowGap * Math.Max(0, groups.Count - 1);
        return StudioDraw.ExpandedMeasure(sum, s, cfg);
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
        var header = StudioDraw.HtmlHeader(p, _k, width, height, s, cfg);
        _toggle = header.Toggle;
        _hide = header.Hide;
        _center = header.Center;
        _battery = null;
        var groups = Build(s, cfg).Groups.OrderBy(g => g.Priority).ThenBy(g => (int)g.Kind).ToList();
        double x0 = header.Pad, y0 = header.ContentTop, w = width - 2 * header.Pad, h = height - header.ContentTop - header.Bottom;
        if (w < 40 || h < 24) return;
        if (groups.Count == 0)
        {
            p.DrawTextCenteredIn(Loc.T("Нет выбранных показателей"), width / 2, y0 + h / 2, 11, Painter.Br(_k.Muted), FontWeights.SemiBold, "Segoe UI", Math.Max(20, w));
            return;
        }

        int cols = Math.Clamp((int)Math.Floor((w + RowGap) / 324), 1, groups.Count);
        int rows = (int)Math.Ceiling(groups.Count / (double)cols);
        double[] rowNat = new double[rows];
        for (int r = 0; r < rows; r++)
        {
            double m = 0;
            for (int c = 0; c < cols; c++)
            {
                int idx = r * cols + c;
                if (idx < groups.Count) m = Math.Max(m, groups[idx].NaturalHeight);
            }
            rowNat[r] = m;
        }
        double sumNat = rowNat.Sum();
        double freeH = h - RowGap * (rows - 1);
        // Ниже запаса 3% строки начинают наезжать друг на друга — переходим к плиточной сводке.
        if (freeH < sumNat * 0.97 || freeH < rows * 54)
        {
            StudioDense.Render(p, _k, x0, y0, w, h, s, cfg);
            return;
        }

        double scale = freeH / sumNat;
        double y = y0;
        for (int r = 0; r < rows; r++)
        {
            double rh = rowNat[r] * scale;
            int start = r * cols;
            int count = Math.Min(cols, groups.Count - start);
            double cw = (w - RowGap * (count - 1)) / count;
            double x = x0;
            for (int c = 0; c < count; c++)
            {
                var g = groups[start + c];
                var card = new Rect(x, y, cw, rh);
                switch (g.Kind)
                {
                    case StudioCardKind.Gpu: DrawGpu(p, card, s, cfg, g.Flags); break;
                    case StudioCardKind.Cpu: DrawCpu(p, card, s, cfg, g.Flags); break;
                    case StudioCardKind.Ram: DrawRam(p, card, s, cfg, g.Flags); break;
                    case StudioCardKind.Fps: DrawFps(p, card, s, cfg); break;
                    case StudioCardKind.Storage: DrawStorage(p, card, s, cfg, g.Flags == 0 ? 3 : g.Flags); break;
                    case StudioCardKind.Board: DrawBoard(p, card, s, cfg); break;
                    case StudioCardKind.Network: DrawNetwork(p, card, s, cfg, g.Flags); break;
                }
                x += cw + RowGap;
            }
            y += rh + RowGap;
        }
    }

    // ---------- палитра и мелкие помощники ----------
    private static Color Col(byte r, byte g, byte b) => Color.FromRgb(r, g, b);
    private Color Ink => _k.Text;
    private Color Ink2 => Painter.Mix(_k.Text, _k.Muted, 0.45);
    private Color ModelColor => Painter.Mix(_k.Muted, _k.Text, 0.55);
    private Color UnitColor => _k.Muted;
    private Color Copper => _k.Id is "ember" or "horizon-ember" ? Col(255, 139, 77) : _k.Accent2;
    private Color Fg => _k.Light ? Colors.Black : Colors.White;
    private Color RuleColor => StudioDraw.A(Fg, (byte)(_k.Light ? 26 : 15));
    private Color Track => StudioDraw.A(Fg, (byte)(_k.Light ? 30 : 20));
    private double CardR => Math.Min(_k.Id is "ember" or "horizon-ember" ? 13 : _k.CardRadius, 13);

    private static string MemoryText(double used, double total) => total > 0 ? Loc.Format("{0} / {1} ГБ", Fmt.N(used, "0.0"), Fmt.N(total, "0.0")) : "—";

    private void CardBg(Painter p, Rect c, Color accent)
    {
        if (_k.Id is "ember" or "horizon-ember")
        {
            var g = new LinearGradientBrush(new GradientStopCollection
            {
                new GradientStop(Painter.Mix(Col(26, 29, 36), accent, 0.07), 0),
                new GradientStop(Col(20, 22, 27), 0.46),
                new GradientStop(Col(15, 17, 21), 1),
            }, new Point(0.90, 0), new Point(0.10, 1));
            g.Freeze();
            p.RoundRect(g, Painter.Br(StudioDraw.A(Colors.White, 17)), 1, c.X, c.Y, c.Width, c.Height, CardR);
            p.RoundRect(null, Painter.Br(StudioDraw.A(Colors.White, 11)), 1, c.X + 1, c.Y + 1, c.Width - 2, c.Height - 2, Math.Max(0, CardR - 1));
        }
        else
        {
            StudioDraw.Card(p, _k, c.X, c.Y, c.Width, c.Height, accent, CardR);
        }
        p.SetClipRounded(c.X, c.Y, c.Width, c.Height, CardR);
    }

    /// <summary>Заголовок карточки: цветная точка-светлячок, разрядка названия и модель справа.</summary>
    private void Head(Painter p, Rect c, Color accent, string title, string model, bool pill = false, bool dot = false, Color? modelColor = null, ImageSource? icon = null)
    {
        double x = c.X + 12, right = c.Right - 12, cy = c.Y + 15.2;
        p.Dc.DrawEllipse(Painter.Br(StudioDraw.A(accent, 34)), null, new Point(x + 2.5, cy), 4.4, 4.4);
        p.Dc.DrawEllipse(Painter.Br(accent), null, new Point(x + 2.5, cy), 2.35, 2.35);
        double titleX = x + 9.2;
        double titleW = StudioDraw.Tracked(p, title.ToUpper(Loc.Culture), titleX, cy - 5.7, 9.7, Ink2, FontWeights.SemiBold, "Segoe UI", 0.8, 150);
        double avail = right - (titleX + titleW + 8);
        if (avail < 12) return;

        if (pill)
        {
            Color pcol = modelColor ?? Painter.Mix(accent, _k.Text, 0.55);
            double maxPill = Math.Min(avail, c.Width * 0.58);
            var probe = p.MakeText(model ?? "", 9, Painter.Br(pcol), FontWeights.Medium, "Segoe UI");
            double extra = icon != null ? 13 : 0;
            double pillW = Math.Min(maxPill, Math.Max(26, Math.Min(probe.Width, maxPill - 14 - extra) + 14 + extra));
            double ph = 16.2, px = right - pillW, py = cy - ph / 2;
            p.RoundRect(Painter.Br(StudioDraw.A(accent, _k.Light ? (byte)20 : (byte)19)),
                Painter.Br(StudioDraw.A(accent, _k.Light ? (byte)76 : (byte)72)), 1, px, py, pillW, ph, ph / 2);
            double tx = px + 7;
            if (icon != null)
            {
                p.Dc.DrawImage(icon, new Rect(tx, py + 3.2, 10, 10));
                tx += 13;
            }
            p.DrawText(model ?? "", tx, py + 3.0, 9, Painter.Br(pcol), FontWeights.Medium, "Segoe UI", Math.Max(6, pillW - (tx - px) - 7));
            return;
        }

        if (string.IsNullOrWhiteSpace(model)) return;
        Color mc = modelColor ?? ModelColor;
        var mf = p.MakeText(model, 10, Painter.Br(mc), FontWeights.Normal, "Segoe UI");
        if (dot)
        {
            if (mf.Width <= avail)
                p.Dc.DrawEllipse(Painter.Br(_k.Good), null, new Point(right - mf.Width - 7.2, cy), 2.1, 2.1);
            p.DrawTextRight(model, right, cy - 5.8, 10, Painter.Br(mc), FontWeights.Normal, "Segoe UI", avail);
        }
        else
        {
            p.DrawTextRight(model, right, cy - 5.8, 10, Painter.Br(mc), FontWeights.Normal, "Segoe UI", avail);
        }
    }

    private double Big(Painter p, double x, double top, string value, string unit, double size, Color color, double unitSize, double unitTop)
    {
        double vw = p.DrawText(value, x, top, size, Painter.Br(color), _k.NumWeight, _k.Num);
        if (!string.IsNullOrEmpty(unit))
            p.DrawText(unit, x + vw + 2.4, top + unitTop, unitSize, Painter.Br(UnitColor), FontWeights.Medium, "Segoe UI");
        return vw;
    }

    /// <summary>Температура справа от крупного числа: подпись сверху, значение и °C по правому краю.</summary>
    private void TempRight(Painter p, double right, double bigTop, double? temp, double size, Color color)
    {
        p.DrawTextRight(Loc.T("Температура"), right, bigTop + 1.5, 9, Painter.Br(_k.Muted), FontWeights.Normal, "Segoe UI", 92);
        string val = temp.HasValue ? Fmt.N(temp.Value) : "—";
        var vf = p.MakeText(val, size, Painter.Br(color), _k.NumWeight, _k.Num);
        var uf = p.MakeText("°C", size * 0.48, Painter.Br(UnitColor), FontWeights.Medium, "Segoe UI");
        double total = vf.Width + (temp.HasValue ? 1.8 + uf.Width : 0);
        double vx = right - total;
        p.DrawText(val, vx, bigTop + 9, size, Painter.Br(color), _k.NumWeight, _k.Num);
        if (temp.HasValue)
            p.DrawText("°C", vx + vf.Width + 1.8, bigTop + 9 + size * 0.58, size * 0.48, Painter.Br(UnitColor), FontWeights.Medium, "Segoe UI");
    }

    private void BigTempLeft(Painter p, double x, double y, double? temp, double size, Color color)
    {
        p.DrawText(Loc.T("Температура"), x, y + 1.5, 9, Painter.Br(_k.Muted), FontWeights.Normal, "Segoe UI");
        Big(p, x, y + 9, temp.HasValue ? Fmt.N(temp.Value) : "—", temp.HasValue ? "°C" : "", size, color, 11, size * 0.62);
    }

    private double Stat(Painter p, double x, double y, string label, string value, Color? valueColor = null, double maxW = 999)
    {
        double lw = StudioDraw.Tracked(p, label.ToUpper(Loc.Culture), x, y + 1.8, 7.6, _k.Muted, FontWeights.SemiBold, "Segoe UI", 0.55, Math.Max(20, maxW));
        double avail = Math.Max(8, maxW - lw - 4.5);
        double vw = p.DrawText(value, x + lw + 4.5, y - 0.2, 9.5, Painter.Br(valueColor ?? Ink2), FontWeights.Medium, _k.Num, avail);
        return lw + 4.5 + vw;
    }

    private void Rule(Painter p, double x1, double x2, double y)
    {
        if (x2 <= x1) return;
        double half = 0.5;
        p.Dc.DrawLine(Painter.Stroke(Painter.Br(RuleColor), 1), new Point(x1, Math.Round(y) + half), new Point(x2, Math.Round(y) + half));
    }

    private void StatBar(Painter p, double x, double y, double w, double h, double fraction, Color accent)
    {
        if (w <= 2) return;
        Color from = StudioDraw.A(_k.Light ? Painter.Mix(accent, _k.Text, 0.15) : accent, 158);
        Color to = accent;
        StudioDraw.Bar(p, x, y, w, h, Math.Clamp(fraction, 0, 1), from, to, Track);
    }

    private void Arrow(Painter p, double x, double yTop, double yBottom, bool down, Color color)
    {
        var pen = Painter.Stroke(Painter.Br(StudioDraw.A(color, _k.Light ? (byte)205 : (byte)225)), 1.15);
        p.Dc.DrawLine(pen, new Point(x, yTop), new Point(x, yBottom));
        double ty = down ? yBottom : yTop;
        double dir = down ? -1 : 1;
        p.Dc.DrawLine(pen, new Point(x, ty), new Point(x - 3.0, ty + 3.2 * dir));
        p.Dc.DrawLine(pen, new Point(x, ty), new Point(x + 3.0, ty + 3.2 * dir));
    }

    // ---------- GPU ----------
    private void DrawGpu(Painter p, Rect c, SensorSnapshot s, AppSettings cfg, int bits)
    {
        bool gLoad = (bits & 1) != 0, gTemp = (bits & 2) != 0, gMem = (bits & 4) != 0, gPow = (bits & 8) != 0, gHot = (bits & 16) != 0;
        Color accent = _k.Tone(0);
        CardBg(p, c, accent);
        try
        {
            Head(p, c, accent, Loc.T("Видеокарта"), s.GpuTitle);
            double x = c.X + 12, right = c.Right - 12, bigY = c.Y + 25;
            if (gLoad)
            {
                Big(p, x, bigY, Fmt.N(s.GpuLoad), "%", 33, Ink, 11.5, 20.5);
                if (gTemp) TempRight(p, right, bigY, s.GpuOk ? s.GpuTemp : null, 22, Copper);
                StatBar(p, x, bigY + 33 + 6, right - x, 4, s.GpuLoad / 100.0, accent);
            }
            else if (gTemp)
            {
                BigTempLeft(p, x, bigY, s.GpuOk ? s.GpuTemp : null, 28, Copper);
            }

            if (gMem || gPow || gHot)
            {
                double footTop = c.Bottom - 20;
                Rule(p, x, right, c.Bottom - 25);
                double sx = x;
                double avail = right - x;
                if (gMem)
                {
                    string mem = MemoryText(s.GpuMemUsedMb / 1024.0, s.GpuMemTotalMb / 1024.0);
                    sx += Stat(p, sx, footTop, "VRAM", mem, maxW: avail) + 8;
                }
                if (gHot)
                {
                    string hs = s.GpuHotspotC.HasValue ? Fmt.N(s.GpuHotspotC.Value) + "°" : "—";
                    sx += Stat(p, sx, footTop, "HOTSPOT", hs, maxW: Math.Max(30, right - sx)) + 8;
                }
                if (gPow)
                {
                    string pw = Loc.Format("{0} Вт", Fmt.N(s.GpuPowerW));
                    Stat(p, sx, footTop, Loc.T("ПИТАНИЕ GPU"), pw, maxW: Math.Max(30, right - sx));
                }
            }
        }
        finally { p.ClearClip(); }
    }

    // ---------- CPU ----------
    private void DrawCpu(Painter p, Rect c, SensorSnapshot s, AppSettings cfg, int bits)
    {
        bool cLoad = (bits & 1) != 0, cTemp = (bits & 2) != 0, cCores = (bits & 4) != 0;
        Color accent = _k.Tone(1);
        CardBg(p, c, accent);
        try
        {
            Head(p, c, accent, Loc.T("Процессор"), s.CpuName);
            double x = c.X + 12, right = c.Right - 12, bigY = c.Y + 25;
            if (cLoad)
            {
                Big(p, x, bigY, s.CpuLoadOk ? Fmt.N(s.CpuLoad) : "—", s.CpuLoadOk ? "%" : "", 33, s.CpuLoadOk ? Ink : _k.Dim, 11.5, 20.5);
                if (cTemp) TempRight(p, right, bigY, s.CpuTempC, 22, Copper);
                double barY = bigY + 33 + 6;
                StatBar(p, x, barY, right - x, 4, s.CpuLoadOk ? s.CpuLoad / 100.0 : 0, accent);
            }
            else if (cTemp)
            {
                BigTempLeft(p, x, bigY, s.CpuTempC, 28, Copper);
            }

            if (cCores)
            {
                double coresTop = cLoad ? c.Y + 25 + 33 + 6 + 4 + 8 : c.Y + 28;
                if (cLoad) Rule(p, x, right, coresTop - 7);
                DrawCores(p, x, coresTop, right - x, s, accent);
            }
        }
        finally { p.ClearClip(); }
    }

    private void DrawCores(Painter p, double x, double y, double w, SensorSnapshot s, Color accent)
    {
        var cores = s.CpuCores;
        if (cores.Length == 0)
        {
            p.DrawText(Loc.T("Нет данных"), x, y + 6, 10, Painter.Br(_k.Muted), FontWeights.Normal, "Segoe UI");
            return;
        }
        double labelY = y + 0.5;
        StudioDraw.Tracked(p, Loc.T("ПО ПОТОКАМ").ToUpper(Loc.Culture), x, labelY, 8.2, _k.Muted, FontWeights.SemiBold, "Segoe UI", 0.6, w - 80);
        double max = cores.Max();
        p.DrawTextRight(Loc.T("МАКС.") + " " + Fmt.N(max) + "%", x + w, labelY - 0.8, 8.6, Painter.Br(StudioDraw.A(_k.Good, 230)), FontWeights.SemiBold, _k.Num, 78);

        int n = Math.Min(cores.Length, 16);
        const double gap = 2, barH = 32;
        double colW = (w - gap * (n - 1)) / n;
        double barW = Math.Min(9, Math.Max(3, colW));
        double barsTop = y + 14;
        for (int i = 0; i < n; i++)
        {
            double cx = x + i * (colW + gap) + colW / 2;
            double bx = cx - barW / 2;
            p.RoundRect(Painter.Br(Track), null, 0, bx, barsTop, barW, barH, 3);
            double f = Math.Clamp(cores[i] / 100.0, 0, 1);
            double fh = Math.Max(f > 0 ? 2.0 : 0.0, f * barH);
            if (fh > 0)
            {
                var g = StudioDraw.Gradient(accent, StudioDraw.A(accent, 128), 90);
                p.RoundRect(g, null, 0, bx, barsTop + barH - fh, barW, fh, 2.5);
            }
            p.DrawTextCenteredIn(Fmt.N(cores[i]), cx, barsTop + barH + 8.0, n > 12 ? 7.6 : 8.0, Painter.Br(_k.Muted), FontWeights.Medium, _k.Num, Math.Max(10, colW + 4));
        }
    }

    // ---------- RAM ----------
    private void DrawRam(Painter p, Rect c, SensorSnapshot s, AppSettings cfg, int bits)
    {
        bool rUse = (bits & 1) != 0, rSpeed = (bits & 2) != 0;
        Color accent = _k.Tone(2);
        CardBg(p, c, accent);
        try
        {
            Head(p, c, accent, Loc.T("Оперативная память"), "");
            double x = c.X + 12, right = c.Right - 12, bigY = c.Y + 25;
            if (rUse)
            {
                Big(p, x, bigY, s.RamTotalGb > 0 ? Fmt.N(s.RamLoadPercent) : "—", s.RamTotalGb > 0 ? "%" : "", 33, s.RamTotalGb > 0 ? Ink : _k.Dim, 11.5, 20.5);
                p.DrawTextRight(MemoryText(s.RamUsedGb, s.RamTotalGb), right, bigY + 11, 10.6, Painter.Br(Ink2), FontWeights.Medium, "Segoe UI", Math.Max(40, right - x - 80));
                StatBar(p, x, bigY + 33 + 6, right - x, 4, s.RamTotalGb > 0 ? s.RamLoadPercent / 100.0 : 0, accent);
            }
            else if (rSpeed)
            {
                p.DrawText(s.RamSpeedText, x, bigY, 24, Painter.Br(Ink), _k.NumWeight, _k.Num, right - x);
                string cfgLine = s.RamConfigText;
                if (!string.IsNullOrWhiteSpace(cfgLine))
                    p.DrawText(cfgLine, x, bigY + 27, 9.5, Painter.Br(_k.Muted), FontWeights.Normal, "Segoe UI", right - x);
            }

            if (rUse && rSpeed)
            {
                double footTop = c.Bottom - 20;
                Rule(p, x, right, c.Bottom - 25);
                p.DrawText(Loc.T("Скорость памяти"), x, footTop + 1, 9.0, Painter.Br(_k.Muted), FontWeights.Normal, "Segoe UI", 130);
                string speed = s.RamSpeedText;
                if (!string.IsNullOrWhiteSpace(s.RamConfigText)) speed += " · " + s.RamConfigText;
                p.DrawTextRight(speed, right, footTop - 0.2, 9.5, Painter.Br(Ink2), FontWeights.Medium, "Segoe UI", Math.Max(60, right - x - 120));
            }
        }
        finally { p.ClearClip(); }
    }

    // ---------- FPS ----------
    private void DrawFps(Painter p, Rect c, SensorSnapshot s, AppSettings cfg)
    {
        Color accent = _k.Tone(3);
        CardBg(p, c, accent);
        try
        {
            string pill = s.FpsOk ? s.FpsLabel : Loc.T(s.FpsStatus);
            Head(p, c, accent, Loc.T("Кадры в секунду"), pill, pill: true, icon: s.FpsOk ? s.FpsAppIcon : null, modelColor: s.FpsOk ? null : _k.Muted);
            double x = c.X + 12, right = c.Right - 12, bigY = c.Y + 25;
            string val = s.FpsOk ? Fmt.N(s.Fps) : "—";
            Big(p, x, bigY, val, "FPS", 33, Ink, 11.5, 20.5);

            if (s.FpsOk)
                DrawFrameBars(p, right, bigY + 6, s, accent);

            var parts = new List<string>();
            if (s.FpsOk && s.Low1Fps.HasValue) parts.Add("1% low " + Fmt.N(Math.Round(s.Low1Fps.Value)));
            if (s.FpsOk && s.FrametimeMs.HasValue) parts.Add(Loc.Format("кадр {0:0.0} мс", s.FrametimeMs.Value));
            string rightText = s.FpsOk && s.GpuBusyMs.HasValue ? Loc.Format("GPU занят {0:0.0} мс", s.GpuBusyMs.Value) : "";
            if (parts.Count > 0 || rightText.Length > 0)
            {
                double footTop = c.Bottom - 20;
                Rule(p, x, right, c.Bottom - 25);
                if (parts.Count > 0)
                    p.DrawText(string.Join(" · ", parts), x, footTop + 1, 9.2, Painter.Br(_k.Muted), FontWeights.Normal, "Segoe UI", right - x - 92);
                if (rightText.Length > 0)
                    p.DrawTextRight(rightText, right, footTop + 0.5, 9.4, Painter.Br(Ink2), FontWeights.Medium, "Segoe UI", 110);
            }
        }
        finally { p.ClearClip(); }
    }

    private void DrawFrameBars(Painter p, double right, double bigTop, SensorSnapshot s, Color accent)
    {
        var hist = s.FrametimeHistory;
        if (hist.Length == 0) return;
        int n = Math.Min(12, hist.Length);
        int startIdx = hist.Length - n;
        double min = double.MaxValue, max = double.MinValue;
        for (int i = 0; i < n; i++)
        {
            double v = hist[startIdx + i];
            if (v <= 0) v = 1;
            min = Math.Min(min, v);
            max = Math.Max(max, v);
        }
        if (max - min < 0.01) { min = 0; max = 1; }
        double totalW = n * 3 + (n - 1) * 3.2;
        double bx = right - totalW;
        double bottom = bigTop + 25;
        for (int i = 0; i < n; i++)
        {
            double v = hist[startIdx + i];
            if (v <= 0) v = 1;
            double t = (v - min) / (max - min);
            double h = 4 + Math.Clamp(t, 0, 1) * 21;
            p.RoundRect(Painter.Br(StudioDraw.A(accent, _k.Light ? (byte)140 : (byte)165)), null, 0, bx, bottom - h, 3, h, 2);
            bx += 6.2;
        }
    }

    // ---------- Накопители ----------
    private void DrawStorage(Painter p, Rect c, SensorSnapshot s, AppSettings cfg, int bits)
    {
        bool sTemp = (bits & 1) != 0, sLoad = (bits & 2) != 0;
        Color accent = _k.Tone(4);
        CardBg(p, c, accent);
        try
        {
            Head(p, c, accent, Loc.T("Накопители"), "");
            var disks = s.Disks.Where(d => cfg.IsDiskVisible(d.Index)).Take(6).ToList();
            double x = c.X + 12, right = c.Right - 12;
            if (disks.Count == 0)
            {
                p.DrawText(Loc.T("Накопители не найдены"), x, c.Y + 34, 10, Painter.Br(_k.Muted), FontWeights.Normal, "Segoe UI", right - x);
                return;
            }
            double rowY = c.Y + 27;
            double rowH = Math.Min(22, Math.Max(12, (c.Bottom - 9 - rowY - 5 * (disks.Count - 1)) / disks.Count));
            double gapY = disks.Count > 1 ? Math.Min(5, Math.Max(2, (c.Bottom - 9 - rowY - rowH * disks.Count) / (disks.Count - 1))) : 0;
            foreach (var d in disks)
            {
                double tile = Math.Min(22, rowH);
                string letter = !string.IsNullOrEmpty(d.Letter) ? d.Letter : !string.IsNullOrEmpty(d.Letters) ? d.Letters[..1] : (d.Index + 1).ToString();
                p.RoundRect(Painter.Br(StudioDraw.A(accent, 27)), Painter.Br(StudioDraw.A(accent, 60)), 1, x, rowY + (rowH - tile) / 2, tile, tile, 7);
                p.DrawTextCenteredIn(letter, x + tile / 2, rowY + (rowH - tile) / 2 + tile / 2 - 0.2, 10, Painter.Br(_k.Light ? Painter.Mix(accent, Colors.Black, 0.25) : accent), FontWeights.SemiBold, _k.Num, tile - 4);

                double mainL = x + tile + 8, mainR = right - (sTemp ? 30 : 0);
                string name = !string.IsNullOrWhiteSpace(d.ShortModel) ? d.ShortModel : d.Model;
                double nameMax = Math.Max(20, mainR - mainL - (sLoad ? 42 : 0));
                p.DrawText(name, mainL, rowY + 1.2, 10, Painter.Br(Ink2), FontWeights.Normal, "Segoe UI", nameMax);

                if (sLoad)
                {
                    double act = d.ActivityPercent ?? 0;
                    string ap = d.ActivityPercent.HasValue ? Fmt.N(act) + "%" : "—";
                    p.DrawTextRight(ap, mainR, rowY - 0.2, 10, Painter.Br(Ink), FontWeights.Medium, _k.Num, 40);
                    double barW = mainR - mainL;
                    if (barW > 8)
                    {
                        StudioDraw.Bar(p, mainL, rowY + rowH - 5, barW, 3, Math.Clamp(act / 100.0, 0, 1),
                            StudioDraw.A(Copper, 165), accent, Track);
                    }
                }
                if (sTemp)
                {
                    string t = d.TempC.HasValue ? Fmt.N(d.TempC.Value) + "°" : "—";
                    Color tc = d.TempC.HasValue ? _k.Good : _k.Dim;
                    p.DrawTextRight(t, right, rowY + 1.2, 10, Painter.Br(tc), FontWeights.SemiBold, _k.Num, 30);
                }
                rowY += rowH + gapY;
            }
        }
        finally { p.ClearClip(); }
    }

    // ---------- Материнская плата ----------
    private void DrawBoard(Painter p, Rect c, SensorSnapshot s, AppSettings cfg)
    {
        Color accent = _k.Tone(5);
        CardBg(p, c, accent);
        try
        {
            Head(p, c, accent, Loc.T("Материнская плата"), Loc.T("датчик платы"));
            double x = c.X + 12, right = c.Right - 12, bigY = c.Y + 25;
            double vw = Big(p, x, bigY, s.BoardTempC.HasValue ? Fmt.N(s.BoardTempC.Value) : "—",
                s.BoardTempC.HasValue ? "°C" : "", 26, Copper, 11, 16.5);
            if (s.BoardTempC.HasValue)
            {
                string txt = Loc.T("Норма").ToUpper(Loc.Culture);
                var tf = p.MakeText(txt, 9, Painter.Br(_k.Good), FontWeights.SemiBold, "Segoe UI");
                double pw = Math.Min(96, tf.Width + 28), ph = 17;
                double px = Math.Max(x + vw + 8, right - pw), py = bigY + 5;
                p.RoundRect(Painter.Br(StudioDraw.A(_k.Good, _k.Light ? (byte)24 : (byte)22)),
                    Painter.Br(StudioDraw.A(_k.Good, _k.Light ? (byte)85 : (byte)54)), 1, px, py, pw, ph, ph / 2);
                double ix = px + 8, iy = py + ph / 2;
                var cp = Painter.Stroke(Painter.Br(_k.Good), 1.25);
                p.Dc.DrawLine(cp, new Point(ix, iy), new Point(ix + 2.8, iy + 2.8));
                p.Dc.DrawLine(cp, new Point(ix + 2.8, iy + 2.8), new Point(ix + 7.2, iy - 2.8));
                p.DrawText(txt, ix + 11, py + 4.1, 9, Painter.Br(_k.Good), FontWeights.SemiBold, "Segoe UI", Math.Max(8, pw - 23));
            }
        }
        finally { p.ClearClip(); }
    }

    // ---------- Сеть и пинг ----------
    private void DrawNetwork(Painter p, Rect c, SensorSnapshot s, AppSettings cfg, int bits)
    {
        bool nNet = (bits & 1) != 0, nPing = (bits & 2) != 0;
        Color accent = _k.NetAccent();
        CardBg(p, c, accent);
        try
        {
            string title = nNet && nPing ? Loc.T("Сеть") + " · " + Loc.T("Пинг") : nNet ? Loc.T("Сеть") : Loc.T("Пинг");
            string model = nNet
                ? (s.NetOk ? (string.IsNullOrWhiteSpace(s.NetAdapterName) ? Loc.T("Подключено") : s.NetAdapterName) : Loc.T("Нет сети"))
                : "";
            Color modelColor = nNet && s.NetOk ? Painter.Mix(_k.Good, Ink, 0.35) : (nNet ? _k.Muted : ModelColor);
            Head(p, c, accent, title, model, dot: nNet && s.NetOk, modelColor: modelColor);

            double x = c.X + 12, right = c.Right - 12, top = c.Y + 25;
            if (nNet)
            {
                Arrow(p, x + 4.2, top + 4, top + 15, true, accent);
                string down = s.NetOk ? Fmt.N(s.NetDownMbps, "0.0") : "—";
                Big(p, x + 13.5, top, down, Loc.T("Мбит/с"), 25, Ink, 9.4, 16.5);

                double upTop = top + 27.5;
                Arrow(p, x + 4.2, upTop + 2, upTop + 12, false, _k.Muted);
                string up = s.NetOk ? Fmt.N(s.NetUpMbps, "0.0") : "—";
                double uw = p.DrawText(up, x + 13.5, upTop, 13, Painter.Br(Ink2), FontWeights.Medium, _k.Num);
                p.DrawText(Loc.T("Мбит/с"), x + 13.5 + uw + 3, upTop + 4.2, 9.0, Painter.Br(_k.Muted), FontWeights.Medium, "Segoe UI");
            }

            if (nPing)
            {
                bool pingOk = s.PingOk && s.PingMs.HasValue;
                string ping = pingOk ? Fmt.N(Math.Round(s.PingMs!.Value)) : "—";
                Color pc = pingOk ? accent : _k.Dim;
                if (nNet)
                {
                    p.DrawTextRight(Loc.T("Пинг"), right, top + 1.0, 9, Painter.Br(_k.Muted), FontWeights.Normal, "Segoe UI", 58);
                    var vf = p.MakeText(ping, 21, Painter.Br(pc), _k.NumWeight, _k.Num);
                    var uf = p.MakeText(Loc.T("мс"), 9.5, Painter.Br(UnitColor), FontWeights.Medium, "Segoe UI");
                    double total = vf.Width + (pingOk ? 2 + uf.Width : 0);
                    double px = right - total;
                    p.DrawText(ping, px, top + 11, 21, Painter.Br(pc), _k.NumWeight, _k.Num);
                    if (pingOk) p.DrawText(Loc.T("мс"), px + vf.Width + 2, top + 23.5, 9.5, Painter.Br(UnitColor), FontWeights.Medium, "Segoe UI");
                }
                else
                {
                    Big(p, x, top, ping, pingOk ? Loc.T("мс") : "", 25, pc, 9.6, 16.5);
                }

                double footTop = c.Bottom - 20;
                Rule(p, x, right, c.Bottom - 25);
                string jitter = s.JitterMs.HasValue ? "±" + Fmt.N(s.JitterMs.Value, "0.0") + " " + Loc.T("мс") : "—";
                p.DrawText(jitter, x, footTop + 1, 9.2, Painter.Br(_k.Muted), FontWeights.Normal, "Segoe UI", (right - x) * 0.5);
                string loss = Loc.T("потери") + " " + Fmt.N(s.PacketLossPercent, "0.#") + "%";
                p.DrawTextRight(loss, right, footTop + 1, 9.2, Painter.Br(Ink2), FontWeights.Normal, "Segoe UI", (right - x) * 0.5);
            }
        }
        finally { p.ClearClip(); }
    }
}
