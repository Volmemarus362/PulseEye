using System.Windows;
using System.Windows.Media;
using PulseEye.Services;
using Color = System.Windows.Media.Color;
using FontWeight = System.Windows.FontWeight;
using FontWeights = System.Windows.FontWeights;
using Point = System.Windows.Point;

namespace PulseEye.Themes;

/// <summary>
/// Мини-полоска телеметрии на панели задач: четыре стиля (aurora, classic, mono, curve)
/// и набор показателей из настроек. При синхронизации с темой виджета полоска берёт
/// её палитру, фон, шрифт и характер, сохраняя выбранный способ раскладки.
/// Рисуется вектором, поэтому одинаково чёткая при любом DPI.
/// </summary>
public static class TaskbarStripView
{
    private const string NumFont = "Bahnschrift, Segoe UI";
    private const string LabelFont = "Segoe UI";

    private sealed class Cell
    {
        public string Key = "";
        public string Main = "";
        public string? Sec;
        public string Label = "";
        public double[]? History;
        public bool Chart;
        public Color Accent;
        public double Width;
    }

    private static Color MetricAccent(string key, StudioLook? look)
    {
        if (look != null)
        {
            return key switch
            {
                "gpu" => look.Tone(0),
                "cpu" => look.Tone(1),
                "ram" => look.Tone(2),
                "net" => look.NetAccent(),
                "ping" => look.Tone(5),
                _ => look.Tone(3),
            };
        }
        return key switch
        {
            "gpu" => Painter.Col(45, 212, 191),
            "cpu" => Painter.Col(56, 189, 248),
            "ram" => Painter.Col(167, 139, 250),
            "net" => Painter.Col(52, 211, 153),
            "ping" => Painter.Col(251, 191, 36),
            _ => Painter.Col(244, 114, 182),
        };
    }

    private static string Str(double value, string format = "0.#") => Fmt.N(value, format);

    private static LinearGradientBrush Gradient(Color top, Color bottom, double angle = 0)
    {
        var brush = new LinearGradientBrush(top, bottom, angle);
        brush.Freeze();
        return brush;
    }

    private static Color A(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

    /// <summary>Рисует полоску слева направо от (0,0) и возвращает её требуемую ширину в DIP.</summary>
    public static double Render(Painter p, double h, SensorSnapshot s, AppSettings cfg, double maxWidth = double.PositiveInfinity)
    {
        string style = cfg.TaskbarStripStyle is "classic" or "mono" or "curve" ? cfg.TaskbarStripStyle : "aurora";
        bool mono = style == "mono";
        bool classic = style == "classic";
        bool charts = style == "curve";
        var look = cfg.TaskbarStripSyncWithWidget ? ThemeRegistry.For(cfg).Look : null;
        bool synced = look != null;
        var keys = TaskbarStripCatalog.Normalize(cfg.TaskbarStripMetrics);

        // Палитра: у каждого стиля свой характер, а синхронизация заменяет её палитрой активной темы.
        Color bgTop, bgBottom, border, ink, sub, labelAccent, classicText;
        switch (style)
        {
            case "classic":
                bgTop = Painter.Col(30, 27, 31); bgBottom = Painter.Col(13, 13, 18);
                border = Painter.Col(176, 138, 80); ink = Painter.Col(247, 240, 226);
                sub = Painter.Col(167, 158, 146); labelAccent = Painter.Col(243, 194, 112);
                classicText = Painter.Col(246, 221, 176);
                break;
            case "mono":
                bgTop = Painter.Col(26, 27, 31); bgBottom = Painter.Col(17, 18, 22);
                border = Painter.Col(112, 116, 126); ink = Painter.Col(240, 241, 244);
                sub = Painter.Col(166, 170, 180); labelAccent = Painter.Col(210, 214, 222);
                classicText = ink;
                break;
            case "curve":
                bgTop = Painter.Col(18, 33, 60); bgBottom = Painter.Col(7, 15, 30);
                border = Painter.Col(86, 140, 210); ink = Painter.Col(240, 246, 255);
                sub = Painter.Col(142, 168, 202); labelAccent = Painter.Col(125, 211, 252);
                classicText = ink;
                break;
            default:
                bgTop = Painter.Col(35, 57, 98); bgBottom = Painter.Col(9, 22, 44);
                border = Painter.Col(76, 194, 214); ink = Colors.White;
                sub = Painter.Col(158, 188, 216); labelAccent = Painter.Col(94, 234, 212);
                classicText = ink;
                break;
        }
        if (look != null)
        {
            bgTop = look.BgTop; bgBottom = look.BgBottom; border = look.Border;
            ink = look.Text; sub = look.Muted; labelAccent = look.Accent; classicText = look.Text;
        }

        string numFont = synced ? look!.Num : style == "classic" ? NumFont : NumFont;
        string labelFont = synced ? look!.Body : LabelFont;
        FontWeight numWeight = synced ? look!.NumWeight : style == "classic" ? FontWeights.SemiBold : FontWeights.Bold;
        FontWeight labelWeight = synced ? look!.NumWeight : FontWeights.SemiBold;

        double valSize = Math.Clamp(h * (classic ? 0.40 : 0.42), 9.5, 14.0);
        double labelSize = Math.Clamp(h * 0.24, 6.6, 8.2);
        double secSize = Math.Max(8.0, valSize * 0.66);
        double gap = style switch { "classic" => 13, "mono" => 10, "curve" => 12, _ => 12 };
        double pad = style switch { "classic" => 12, "mono" => 11, _ => 13 };
        double markerW = style == "aurora" ? 8 : style == "classic" ? 7 : 0;
        double chartW = charts ? Math.Clamp(h * 1.5, 34, 52) : 0;
        double chartH = charts ? h * 0.55 : 0;
        double chartGap = charts ? 6 : 0;

        var cells = new List<Cell>();
        foreach (string key in keys)
        {
            string main, label;
            string? sec = null;
            double[]? hist = null;
            switch (key)
            {
                case "cpu":
                    main = s.CpuLoadOk ? Str(Math.Round(s.CpuLoad)) + "%" : "—";
                    sec = s.CpuTempC.HasValue ? Str(s.CpuTempC.Value) + "°" : null;
                    label = "CPU"; hist = s.CpuHistory; break;
                case "gpu":
                    main = s.GpuOk ? Str(Math.Round(s.GpuLoad)) + "%" : "—";
                    sec = s.GpuTempOk ? Str(s.GpuTemp) + "°" : null;
                    label = "GPU"; hist = s.GpuHistory; break;
                case "ram":
                    main = s.RamTotalGb > 0 ? Str(Math.Round(s.RamLoadPercent)) + "%" : "—"; label = "RAM"; break;
                case "net":
                    main = s.NetOk ? "↓" + Str(s.NetDownMbps) : "—";
                    sec = s.NetOk ? "↑" + Str(s.NetUpMbps) : null;
                    label = "NET"; break;
                case "ping":
                    main = s.PingOk && s.PingMs.HasValue ? Str(Math.Round(s.PingMs.Value)) + " ms" : "—";
                    label = "PING"; break;
                case "fps":
                    main = s.FpsOk ? Str(Math.Round(s.Fps)) : "—"; label = "FPS"; break;
                default: continue;
            }
            Color accent = mono ? Painter.Mix(ink, sub, 0.35) : MetricAccent(key, look);
            bool chart = HasChart(charts, key);
            var cell = new Cell { Key = key, Main = main, Sec = sec, Label = label, History = hist, Chart = chart, Accent = accent };
            if (classic)
            {
                string text = label + " " + main + (sec != null ? " " + sec : "");
                cell.Width = markerW + p.MakeText(text, valSize, Painter.Br(classicText), numWeight, numFont).Width;
            }
            else
            {
                var mainFt = p.MakeText(main, valSize, Painter.Br(ink), numWeight, numFont);
                var secFt = sec != null ? p.MakeText(sec, secSize, Painter.Br(ink), numWeight, numFont) : null;
                var labelFt = p.MakeText(label, labelSize, Painter.Br(labelAccent), labelWeight, labelFont);
                double textW = Math.Max(labelFt.Width, mainFt.Width + (secFt != null ? 4 + secFt.Width : 0));
                cell.Width = markerW + textW + (chart ? chartW + chartGap : 0);
            }
            // Keep the first metric readable on narrow, high-DPI taskbars.
            if (cells.Count == 0 && cell.Chart && pad * 2 + cell.Width > maxWidth)
            {
                cell.Chart = false;
                cell.Width -= chartW + chartGap;
            }
            if (cells.Count == 0 && cell.Sec != null && pad * 2 + cell.Width > maxWidth)
            {
                cell.Sec = null;
                double compact = p.MakeText(classic ? label + " " + main : main, valSize, Painter.Br(ink), numWeight, numFont).Width;
                cell.Width = markerW + (classic ? compact : Math.Max(compact, p.MakeText(label, labelSize, Painter.Br(labelAccent), labelWeight, labelFont).Width));
            }
            if (pad * 2 + cells.Sum(c => c.Width) + gap * cells.Count + cell.Width > maxWidth) break;
            cells.Add(cell);
        }

        if (cells.Count == 0 && double.IsFinite(maxWidth)) return 0;
        double width = cells.Count == 0
            ? pad * 2 + 14
            : pad * 2 + cells.Sum(c => c.Width) + gap * (cells.Count - 1);

        double radius = style switch { "aurora" => 11, "classic" => 5, "mono" => 3, _ => 8 };
        if (synced)
        {
            radius = look!.Flavor switch
            {
                StudioFlavor.Obsidian => 2.5,
                StudioFlavor.Neon => 11,
                StudioFlavor.Paper => 7,
                StudioFlavor.Midnight => 10,
                StudioFlavor.Ember => 8,
                _ => 10,
            };
        }
        radius = Math.Min(radius, h / 2 - 0.5);

        Color bgA = synced ? A(bgTop, look!.Light ? (byte)250 : (byte)240) : MonoAlpha(bgTop, style);
        Color bgB = synced ? A(bgBottom, look!.Light ? (byte)250 : (byte)244) : MonoAlpha(bgBottom, style);
        Brush fill = mono && !synced
            ? Painter.Br(A(bgTop, 246))
            : Gradient(bgA, bgB);
        byte borderAlpha = (byte)(synced ? (look!.Light ? 185 : 155) : style == "aurora" ? 165 : style == "mono" ? 135 : 150);
        Color borderColor = A(border, borderAlpha);

        p.RoundRect(fill, Painter.Br(borderColor), 1, 0.5, 1, width - 1, h - 2, radius);
        p.SetClipRounded(0.5, 1, width - 1, h - 2, radius);
        DrawOrnaments(p, style, look, width, h, radius, ink, sub, labelAccent, bgB);
        p.ClearClip();

        double x = pad, cy = h / 2;
        for (int i = 0; i < cells.Count; i++)
        {
            var c = cells[i];
            if (classic)
            {
                // Тёплая строка-табло: цветные засечки показателей, разделители и один ряд текста.
                p.RoundRect(Painter.Br(mono ? sub : A(c.Accent, 220)), null, 0, x + 1.2, cy - Math.Min(5, h * 0.2), 2.4, Math.Min(10, h * 0.4), 1.2);
                string text = c.Label + " " + c.Main + (c.Sec != null ? " " + c.Sec : "");
                Color tc = mono ? ink : classicText;
                var ft = p.MakeText(text, valSize, Painter.Br(tc), numWeight, numFont);
                p.DrawText(text, x + markerW, cy - ft.Height / 2, valSize, Painter.Br(tc), numWeight, numFont);
                if (i < cells.Count - 1)
                {
                    double sx = x + c.Width + gap / 2;
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(synced ? border : labelAccent, 96)), 1),
                        new Point(sx, h * 0.26), new Point(sx, h * 0.74));
                }
                x += c.Width + gap;
                continue;
            }

            double tx = x;
            if (c.Chart)
            {
                double chartY = cy - chartH / 2;
                Color chartFill = synced && look!.Light ? A(ink, 16) : Painter.Col(255, 255, 255, 18);
                p.RoundRect(Painter.Br(chartFill), Painter.Br(A(c.Accent, 86)), 0.8,
                    x, chartY, chartW, chartH, 3.5);
                if (c.History is { Length: >= 2 } hist)
                    p.Sparkline(hist, x + 3, chartY + 2, chartW - 6, chartH - 4, c.Accent);
                tx = x + chartW + chartGap;
            }
            if (style == "aurora")
            {
                p.RoundRect(Painter.Br(A(c.Accent, 235)), null, 0, tx + 0.5, cy - 2.2, 3.2, 4.4, 1.6);
                tx += markerW;
            }

            var mainFt = p.MakeText(c.Main, valSize, Painter.Br(ink), numWeight, numFont);
            var labelFt = p.MakeText(c.Label, labelSize, Painter.Br(ink), labelWeight, labelFont);
            var secFt = c.Sec != null ? p.MakeText(c.Sec!, secSize, Painter.Br(ink), numWeight, numFont) : null;
            double totalH = mainFt.Height + labelFt.Height - 2.5;
            double topText = cy - totalH / 2;

            Color mainColor = style == "curve" ? Painter.Mix(c.Accent, ink, 0.42) : ink;
            if (mono) mainColor = ink;
            p.DrawText(c.Main, tx, topText, valSize, Painter.Br(mainColor), numWeight, numFont);
            if (secFt != null)
            {
                Color secColor;
                if (c.Key == "gpu")
                    secColor = s.GpuTempOk ? TempInk(s.GpuTemp, sub, synced, look) : sub;
                else if (c.Key == "cpu")
                    secColor = s.CpuTempC.HasValue ? TempInk(s.CpuTempC.Value, sub, synced, look) : sub;
                else
                    secColor = mono ? sub : c.Accent;
                double secY = topText + mainFt.Baseline - secFt.Baseline;
                p.DrawText(c.Sec!, tx + mainFt.Width + 4, secY, secSize, Painter.Br(secColor), numWeight, numFont);
            }
            Color labelColor = mono ? sub : Painter.WithAlpha(Painter.Mix(c.Accent, ink, synced ? 0.28 : 0.22), (byte)238);
            if (style == "curve" && !synced) labelColor = Painter.WithAlpha(Painter.Mix(c.Accent, Colors.White, 0.35), (byte)230);
            p.DrawText(c.Label, tx, topText + mainFt.Height - 2.5, labelSize, Painter.Br(labelColor), labelWeight, labelFont);
            x += c.Width + gap;
        }
        return width;
    }

    private static Color MonoAlpha(Color c, string style)
    {
        byte alpha = style switch { "aurora" => 244, "classic" => 249, "mono" => 246, _ => 246 };
        return Color.FromArgb(alpha, c.R, c.G, c.B);
    }

    private static Color TempInk(double temp, Color sub, bool synced, StudioLook? look)
    {
        if (synced && look!.Light) return Painter.Mix(look.Warn, sub, 0.15);
        return Painter.TempColor(temp);
    }

    /// <summary>Фоновая графика стиля и синхронизированной темы. Текст рисуется поверх, вне клипа.</summary>
    private static void DrawOrnaments(Painter p, string style, StudioLook? look, double w, double h, double radius,
        Color ink, Color sub, Color accent, Color bottom)
    {
        double x0 = Math.Min(radius + 4, w / 2), x1 = Math.Max(w - radius - 4, w / 2);
        if (look != null)
        {
            switch (look.Flavor)
            {
                case StudioFlavor.Obsidian:
                    // Уголки-кронштейны, как у карточек Obsidian.
                    double m = 4.5, len = Math.Min(6, h * 0.22);
                    var pen = Painter.Stroke(Painter.Br(A(look.Border, 185)), 1);
                    p.Dc.DrawLine(pen, new Point(m, m + len), new Point(m, m));
                    p.Dc.DrawLine(pen, new Point(m, m), new Point(m + len, m));
                    p.Dc.DrawLine(pen, new Point(w - m - len, m), new Point(w - m, m));
                    p.Dc.DrawLine(pen, new Point(w - m, m), new Point(w - m, m + len));
                    p.Dc.DrawLine(pen, new Point(m, h - m - len), new Point(m, h - m));
                    p.Dc.DrawLine(pen, new Point(m, h - m), new Point(m + len, h - m));
                    p.Dc.DrawLine(pen, new Point(w - m - len, h - m), new Point(w - m, h - m));
                    p.Dc.DrawLine(pen, new Point(w - m, h - m), new Point(w - m, h - m - len));
                    break;
                case StudioFlavor.Neon:
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(look.GlowA, 40)), 3), new Point(x0, 2.4), new Point(x1, 2.4));
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(look.Accent, 230)), 1.1), new Point(x0, 2.4), new Point(x1, 2.4));
                    p.RoundRect(Painter.Br(A(look.Accent2, 210)), null, 0, x0, h - 3.2, Math.Min(38, (x1 - x0) * 0.35), 1.4, 0.7);
                    break;
                case StudioFlavor.Paper:
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(look.Border, 90)), 1), new Point(x0, 2.2), new Point(x1, 2.2));
                    p.RoundRect(Painter.Br(A(look.Accent2, 200)), null, 0, x0, 3.2, 10, 2, 1);
                    break;
                case StudioFlavor.Midnight:
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(look.Accent, 150)), 1), new Point(x0, 2.1), new Point(x1, 2.1));
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(look.Accent2, 55)), 2.4), new Point(x0 + 6, 2.9), new Point(Math.Min(x1, x0 + 52), 2.9));
                    break;
                case StudioFlavor.Ember:
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(look.Accent, 170)), 1.1), new Point(x0, 2.1), new Point(x1, 2.1));
                    p.RoundRect(Painter.Br(A(look.Accent, 190)), null, 0, x0, h - 3.1, 14, 1.6, 0.8);
                    break;
                default:
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(look.Accent, 95)), 1), new Point(x0, 2.1), new Point(x1, 2.1));
                    p.RoundRect(Painter.Br(A(look.Accent2, 175)), null, 0, x0, 3.2, 12, 1.5, 0.7);
                    break;
            }
            return;
        }

        switch (style)
        {
            case "aurora":
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(accent, 70)), 1), new Point(x0, 2), new Point(x1, 2));
                p.RoundRect(Painter.Br(A(accent, 190)), null, 0, x0, 3, Math.Min(18, (x1 - x0) * 0.2), 1.6, 0.8);
                p.RoundRect(Painter.Br(A(accent, 48)), null, 0, x0 + 24, 3, Math.Min(46, (x1 - x0) * 0.3), 1.6, 0.8);
                break;
            case "classic":
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(accent, 165)), 1), new Point(x0, 2.2), new Point(x1, 2.2));
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(accent, 70)), 1), new Point(x0, h - 2.2), new Point(x1, h - 2.2));
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(accent, 145)), 1), new Point(4.5, h * 0.3), new Point(4.5, h * 0.7));
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(accent, 145)), 1), new Point(w - 4.5, h * 0.3), new Point(w - 4.5, h * 0.7));
                break;
            case "mono":
            {
                double m = 4, len = Math.Min(5, h * 0.2);
                var pen = Painter.Stroke(Painter.Br(A(sub, 150)), 1);
                p.Dc.DrawLine(pen, new Point(m, m + len), new Point(m, m));
                p.Dc.DrawLine(pen, new Point(m, m), new Point(m + len, m));
                p.Dc.DrawLine(pen, new Point(w - m - len, h - m), new Point(w - m, h - m));
                p.Dc.DrawLine(pen, new Point(w - m, h - m), new Point(w - m, h - m - len));
                break;
            }
            default:
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(Painter.Col(125, 211, 252), 90)), 1), new Point(x0, 2.1), new Point(x1, 2.1));
                double step = 13;
                for (double tx = x0 + 6; tx < x1 - 4; tx += step)
                {
                    double th = ((int)((tx - x0) / step) % 3 == 0) ? 2.4 : 1.3;
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(sub, 90)), 0.8), new Point(tx, 2.6), new Point(tx, 2.6 + th));
                }
                break;
        }
    }

    // Мини-график есть только у ЦП и ГП: для остальных показателей истории нет,
    // и пустая рамка выглядела бы как сломанный виджет.
    private static bool HasChart(bool charts, string key) => charts && key is "cpu" or "gpu";

    private static Brush AuroraFill()
    {
        var brush = new LinearGradientBrush(
            Painter.Col(42, 68, 118, 244), Painter.Col(9, 23, 46, 248), 0);
        brush.Freeze();
        return brush;
    }
}
