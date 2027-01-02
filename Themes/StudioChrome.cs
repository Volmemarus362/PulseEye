using System.Globalization;
using System.Windows;
using System.Windows.Media;
using PulseEye.Services;
using Color = System.Windows.Media.Color;
using Brush = System.Windows.Media.Brush;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using FontWeight = System.Windows.FontWeight;
using FontWeights = System.Windows.FontWeights;

namespace PulseEye.Themes;

/// <summary>Единая палитра для нового адаптивного движка тем (вертикаль, горизонталь, компакт).</summary>
internal sealed class StudioLook
{
    public string Id = "", Title = "PulseEye", Subtitle = "", Body = "Segoe UI", Num = "Bahnschrift";
    public bool Light, Horizon;
    public FontWeight NumWeight = FontWeights.SemiBold;
    public Color BgTop, BgBottom, Border, Card, CardBorder, Accent, Accent2, Text, Muted, Dim, Good, Warn, Bad, GlowA, GlowB;
    public double Radius = 18, CardRadius = 15;
    public bool NoGlow, Tinted;

    /// <summary>Характер оформления: общий для вертикального и горизонтального форматов.</summary>
    public StudioFlavor Flavor
    {
        get
        {
            string id = Id.ToLowerInvariant();
            if (id.StartsWith("horizon-", StringComparison.Ordinal)) id = id.Substring(8);
            return id switch
            {
                "obsidian" => StudioFlavor.Obsidian,
                "neon" => StudioFlavor.Neon,
                "paper" => StudioFlavor.Paper,
                "midnight" => StudioFlavor.Midnight,
                "ember" => StudioFlavor.Ember,
                _ => StudioFlavor.Graphite,
            };
        }
    }

    /// <summary>Семантический акцент окна показателя. Тёмные дизайны меняют не только
    /// рамку приложения, но и палитру самих карточек: серебро Obsidian, неон Neon,
    /// лёд Midnight, янтарь Ember. Slot: 0 GPU, 1 CPU, 2 RAM, 3 FPS, 4 SSD, 5 MB/доп.</summary>
    public Color Tone(int slot)
    {
        switch (Id.ToLowerInvariant())
        {
            case "obsidian":
            case "horizon-obsidian":
            {
                Color[] steel = { Col(226,232,240), Col(148,163,184), Col(203,213,225), Col(186,200,216), Col(125,211,252), Col(148,163,184) };
                return steel[Math.Clamp(slot, 0, steel.Length - 1)];
            }
            case "neon":
            case "horizon-neon":
            {
                Color[] neon = { Col(255,79,216), Col(34,211,238), Col(192,132,252), Col(74,222,128), Col(129,140,248), Col(244,114,182) };
                return neon[Math.Clamp(slot, 0, neon.Length - 1)];
            }
            case "midnight":
            case "horizon-midnight":
            {
                Color[] ice = { Col(34,211,238), Col(96,165,250), Col(129,140,248), Col(56,189,248), Col(125,211,252), Col(103,232,249) };
                return ice[Math.Clamp(slot, 0, ice.Length - 1)];
            }
            case "ember":
            case "horizon-ember":
            {
                // Тот же смысл цветов, что в центре управления Ember: ГП — янтарь,
                // ЦП — зелёный, ОЗУ и накопители — голубой, плата — янтарь-2.
                Color[] fire = { Col(255,177,92), Col(126,217,160), Col(143,184,255), Col(255,177,92), Col(255,177,92), Col(255,139,77) };
                return fire[Math.Clamp(slot, 0, fire.Length - 1)];
            }
            case "paper":
                return slot == 0 ? Accent : slot == 1 ? Accent2 : Painter.Mix(Accent, Accent2, slot / 10.0);
            case "horizon":
                return slot switch { 0 => Accent, 1 => Accent2, 2 => GlowB, 3 => Good, 4 => Accent2, _ => Warn };
            default:
            {
                Color[] g = { Col(45,212,191), Col(56,189,248), Col(167,139,250), Col(52,211,153), Col(129,140,248), Col(244,114,182) };
                return g[Math.Clamp(slot, 0, g.Length - 1)];
            }
        }
    }

    private static Color Col(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

    /// <summary>Сетевой акцент: в Ember — голубой, как панель сети в центре управления; у остальных — слот ЦП.</summary>
    public Color NetAccent() => Id.ToLowerInvariant() is "ember" or "horizon-ember" ? Col(132, 199, 255) : Tone(1);

    public static StudioLook From(ThemeSpec s) => new()
    {
        Id = s.Id, Title = s.HeaderTitle, Subtitle = s.HeaderSubtitle, Body = s.BodyFont, Num = s.NumFont,
        NumWeight = s.NumWeight, Light = s.Light,
        BgTop = s.BgTop, BgBottom = s.BgBottom, Border = s.Border, Card = s.Card, CardBorder = s.CardBorder,
        Accent = s.Accent, Accent2 = s.Accent2, Text = s.Text, Muted = s.Muted, Dim = s.Dim,
        Good = s.Good, Warn = s.Warn, Bad = s.Bad, GlowA = s.Accent, GlowB = s.Accent2,
        Radius = s.Radius, CardRadius = s.CardRadius, NoGlow = !s.Glow && !s.Shadow,
        Tinted = s.Id is "obsidian" or "neon" or "midnight" or "ember" or "graphite",
    };

    public static StudioLook From(HorizonPalette p) => new()
    {
        Id = p.Id, Title = "PulseEye", Subtitle = p.Subtitle, Body = "Segoe UI", Num = "Bahnschrift",
        NumWeight = FontWeights.SemiBold,
        Light = 0.2126 * p.BgTop.R + 0.7152 * p.BgTop.G + 0.0722 * p.BgTop.B > 150,
        Horizon = true,
        BgTop = p.BgTop, BgBottom = p.BgBottom, Border = p.Border,
        Card = Painter.Mix(p.BgTop, p.Ink, 0.035), CardBorder = p.TileBorder,
        Accent = p.Teal, Accent2 = p.Sky, Text = p.Ink, Muted = p.Muted, Dim = p.Dim,
        Good = p.Good ?? p.Teal, Warn = p.Amber, Bad = p.Pink, GlowA = p.Teal, GlowB = p.Sky,
        Radius = 18, CardRadius = 16,
        NoGlow = p.Id is "horizon-obsidian",
        Tinted = p.Id is "horizon-obsidian" or "horizon-neon" or "horizon-midnight" or "horizon-ember" or "horizon-graphite",
    };
}

internal readonly record struct StudioHeader(Rect Toggle, Rect? Hide, Rect? Center, double Top, double Size, double Pad, double Bottom, double ContentTop, double BrandRight, Rect? Battery = null);

/// <summary>Общая графика нового поколения: фон, шапка, стеклянные поверхности, кнопки.</summary>
internal static class StudioDraw
{
    // В развёрнутом виде часы и заряд HID живут на второй строке шапки.
    // Высота окна должна учитывать эту строку, иначе карточкам не хватает места
    // и они раньше времени уходят в плотную сводку.
    internal static bool HasHeaderTail(SensorSnapshot s, AppSettings cfg) =>
        cfg.ShowClock || (cfg.ShowHidBattery && s.WirelessBatteries.Any(b => b.ReportsLevel));

    internal static double ExpandedMeasure(double contentSum, SensorSnapshot s, AppSettings cfg)
    {
        // Шапка вертикального виджета: логотип 38px, затем строка HID/часов и отступ до карточек.
        // contentTop (83/56) + нижний отступ 12.
        return (HasHeaderTail(s, cfg) ? 95 : 68) + contentSum;
    }

    public static LinearGradientBrush Gradient(Color a, Color b, double angle = 0)
    {
        var g = new LinearGradientBrush(a, b, angle);
        g.Freeze();
        return g;
    }

    public static Color Opaque(Color c) => Color.FromArgb(255, c.R, c.G, c.B);
    public static Color A(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

    public static void Backdrop(Painter p, StudioLook k, double w, double h, AppSettings cfg)
    {
        double opacity = Fmt.Clamp(cfg.BackgroundOpacity, 0.35, 1.0);
        byte alpha = (byte)Math.Round(255 * opacity);
        p.RoundRect(Gradient(A(k.BgTop, alpha), A(k.BgBottom, alpha), 90), null, 0, 0, 0, w, h, k.Radius);
        p.SetClipRounded(0, 0, w, h, k.Radius);

        // Мягкие цветные источники света: дают глубину, но не отвлекают от цифр.
        bool ember = k.Id is "ember" or "horizon-ember";
        if (!k.NoGlow)
        {
            Glow(p, w * 0.86, h * 0.02, Math.Max(120, Math.Min(w * 0.58, 360)), Math.Max(90, Math.Min(h * 0.45, 240)), k.GlowA, k.Light ? (byte)18 : ember ? (byte)10 : (byte)43);
            Glow(p, w * 0.08, h * 0.82, Math.Max(130, Math.Min(w * 0.62, 390)), Math.Max(100, Math.Min(h * 0.55, 270)), k.GlowB, k.Light ? (byte)13 : ember ? (byte)7 : (byte)30);
        }
        if (!k.Light)
        {
            Glow(p, w * 0.48, h * 1.04, Math.Max(100, w * 0.45), Math.Max(60, h * 0.30), k.Accent, ember ? (byte)5 : (byte)13);
            // Тонкий световой блик по верхней кромке.
            var sheen = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(A(k.Accent, 0), 0),
                    new GradientStop(A(Painter.Mix(k.Accent, Colors.White, 0.35), 115), 0.5),
                    new GradientStop(A(k.Accent2, 0), 1),
                }, new Point(0, 0), new Point(1, 0));
            sheen.Freeze();
            p.Dc.DrawLine(new Pen(sheen, 1), new Point(k.Radius, 0.7), new Point(w - k.Radius, 0.7));
        }
        Decor(p, k, w, h, opacity);
        p.ClearClip();
        p.RoundRect(null, Painter.Br(k.Border), 1, 0.5, 0.5, w - 1, h - 1, k.Radius);
    }

    // Узорчатый слой фона: у каждого дизайна собственная фактура, достаточно тихая,
    // чтобы не спорить с цифрами и работать под карточками.
    private static void Decor(Painter p, StudioLook k, double w, double h, double q)
    {
        double Frac(double v) => v - Math.Floor(v);
        byte Al(double a) => (byte)Math.Clamp(Math.Round(a * q), 0, 255);
        if (w < 40 || h < 24) return;
        switch (k.Flavor)
        {
            case StudioFlavor.Graphite:
            {
                if (h < 110) break;
                for (int i = 0; ; i++)
                {
                    double gx = 20 + i * 46;
                    if (gx >= w) break;
                    byte a = Al(i % 3 == 0 ? 20 : 11);
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(k.Accent, a)), 1), new Point(gx, 0), new Point(gx, h));
                }
                for (double gy = h - 28; gy > 0; gy -= 46)
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(k.Accent, Al(10))), 1), new Point(0, gy), new Point(w, gy));
                var beam = new LinearGradientBrush(new GradientStopCollection
                {
                    new GradientStop(A(k.Accent, 0), 0),
                    new GradientStop(A(k.Accent, Al(26)), 0.5),
                    new GradientStop(A(k.Accent2, 0), 1),
                }, new Point(0, 0), new Point(1, 1));
                beam.Freeze();
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(w * 0.58, 0), true, true);
                    c.LineTo(new Point(w * 0.98, h), true, false);
                    c.LineTo(new Point(w * 0.70, h), true, false);
                    c.LineTo(new Point(w * 0.36, 0), true, false);
                }
                g.Freeze();
                p.Dc.DrawGeometry(beam, null, g);
                break;
            }
            case StudioFlavor.Obsidian:
            {
                if (h < 110) break;
                var hatch = Painter.Stroke(Painter.Br(Color.FromArgb(Al(11), 203, 213, 225)), 1);
                for (double off = -h; off < w; off += 24)
                    p.Dc.DrawLine(hatch, new Point(off, h), new Point(off + h, 0));
                double inset = 8;
                p.RoundRect(null, Painter.Br(Color.FromArgb(Al(26), 226, 232, 240)), 1, inset, inset, w - 2 * inset, h - 2 * inset, Math.Max(2, k.Radius - 4));
                // Уголковые насечки — как на приборной панели.
                var mark = Painter.Stroke(Painter.Br(Color.FromArgb(Al(86), 226, 232, 240)), 1.4);
                p.Dc.DrawLine(mark, new Point(inset, inset + 12), new Point(inset, inset));
                p.Dc.DrawLine(mark, new Point(inset, inset), new Point(inset + 12, inset));
                p.Dc.DrawLine(mark, new Point(w - inset, h - inset - 12), new Point(w - inset, h - inset));
                p.Dc.DrawLine(mark, new Point(w - inset, h - inset), new Point(w - inset - 12, h - inset));
                break;
            }
            case StudioFlavor.Neon:
            {
                if (h < 120) break;
                double horizon = h * 0.60;
                for (double gx = 12; gx < w; gx += 52)
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(k.Accent, Al(16))), 1), new Point(gx, horizon - 26), new Point(gx, h));
                for (int i = 1; i <= 8; i++)
                {
                    double t = i / 8.0;
                    double gy = horizon + (h - horizon) * Math.Pow(t, 1.7);
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(k.Accent2, Al(16 + i * 2))), 1), new Point(0, gy), new Point(w, gy));
                }
                var line = new LinearGradientBrush(new GradientStopCollection
                {
                    new GradientStop(A(k.Accent, 0), 0),
                    new GradientStop(A(k.Accent, Al(120)), 0.35),
                    new GradientStop(A(k.Accent2, Al(120)), 0.65),
                    new GradientStop(A(k.Accent2, 0), 1),
                }, new Point(0, 0), new Point(1, 0));
                line.Freeze();
                p.Dc.DrawLine(new Pen(line, 1.4), new Point(0, horizon), new Point(w, horizon));
                Glow(p, w * 0.5, horizon, w * 0.55, Math.Max(22, h * 0.08), k.Accent, Al(22));
                break;
            }
            case StudioFlavor.Paper:
            {
                if (h < 110) break;
                var rule = Painter.Stroke(Painter.Br(Color.FromArgb(Al(22), 120, 100, 70)), 1);
                for (double gy = 24; gy < h; gy += 30)
                    p.Dc.DrawLine(rule, new Point(0, gy), new Point(w, gy));
                double margin = Math.Clamp(w * 0.06, 18, 30);
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(Color.FromArgb(Al(42), k.Accent2.R, k.Accent2.G, k.Accent2.B)), 1), new Point(margin, 0), new Point(margin, h));
                var mark = Painter.Stroke(Painter.Br(Color.FromArgb(Al(95), k.Accent.R, k.Accent.G, k.Accent.B)), 1.2);
                p.Dc.DrawLine(mark, new Point(10, 12), new Point(22, 12));
                p.Dc.DrawLine(mark, new Point(10, 8), new Point(10, 16));
                p.Dc.DrawLine(mark, new Point(w - 22, h - 12), new Point(w - 10, h - 12));
                p.Dc.DrawLine(mark, new Point(w - 10, h - 16), new Point(w - 10, h - 8));
                break;
            }
            case StudioFlavor.Midnight:
            {
                if (h < 110) break;
                int count = Math.Min(90, Math.Max(22, (int)(w * h / 5200)));
                for (int i = 1; i <= count; i++)
                {
                    double sx = Frac(i * 0.754877666 + 0.17) * w;
                    double sy = Frac(i * 0.569840291 + 0.31) * h;
                    double sr = 0.55 + Frac(i * 0.318309886) * 1.15;
                    byte sa = Al(32 + Frac(i * 0.618033989) * 72);
                    p.Dc.DrawEllipse(Painter.Br(Color.FromArgb(sa, k.Text.R, k.Text.G, k.Text.B)), null, new Point(sx, sy), sr, sr);
                }
                Glow(p, w * 0.22, h * 0.05, w * 0.5, Math.Max(45, h * 0.16), k.Accent2, Al(20));
                Glow(p, w * 0.85, h * 0.24, w * 0.4, Math.Max(40, h * 0.14), k.Accent, Al(14));
                var horizon = new LinearGradientBrush(new GradientStopCollection
                {
                    new GradientStop(A(k.Accent2, 0), 0),
                    new GradientStop(A(k.Accent2, Al(66)), 0.5),
                    new GradientStop(A(k.Accent, 0), 1),
                }, new Point(0, 0), new Point(1, 0));
                horizon.Freeze();
                p.Dc.DrawLine(new Pen(horizon, 1), new Point(0, h - 26), new Point(w, h - 26));
                break;
            }
            case StudioFlavor.Ember:
            {
                if (h < 110) break;
                Glow(p, w * 0.5, h * 1.02, w * 0.62, Math.Max(70, h * 0.22), k.Accent, Al(18));
                int count = Math.Min(48, Math.Max(14, (int)(w / 9)));
                for (int i = 1; i <= count; i++)
                {
                    double t = Frac(i * 0.381966 + 0.17);
                    double sx = Frac(i * 0.618033989 + 0.43) * w;
                    double sy = h * (0.42 + 0.56 * t);
                    double sr = 0.6 + Frac(i * 0.754877666) * 1.35;
                    byte sa = Al(14 + (1 - t) * 46);
                    Color sc = Painter.Mix(k.Accent, k.Accent2, Frac(i * 0.27));
                    p.Dc.DrawEllipse(Painter.Br(Color.FromArgb(sa, sc.R, sc.G, sc.B)), null, new Point(sx, sy), sr, sr);
                }
                break;
            }
        }
    }

    public static void Glow(Painter p, double cx, double cy, double rx, double ry, Color c, byte a)
    {
        var rg = new RadialGradientBrush(A(c, a), A(c, 0));
        rg.Freeze();
        p.Dc.DrawEllipse(rg, null, new Point(cx, cy), rx, ry);
    }

    public static void Card(Painter p, StudioLook k, double x, double y, double w, double h, Color accent, double radius = 14, bool strong = false)
    {
        var flavor = k.Flavor;
        // В Ember все карточки виджета — тёмные с янтарной обводкой, как в центре управления.
        if (flavor == StudioFlavor.Ember) accent = k.Accent;
        radius = flavor switch
        {
            StudioFlavor.Obsidian => Math.Min(radius, 8),
            StudioFlavor.Neon => Math.Min(radius, 10),
            StudioFlavor.Paper => Math.Min(radius, 9),
            StudioFlavor.Midnight => Math.Min(radius, 12),
            StudioFlavor.Ember => Math.Min(radius, 11),
            _ => Math.Min(radius, 12),
        };
        bool large = w >= 90 && h >= 44;
        switch (flavor)
        {
            case StudioFlavor.Obsidian:
            {
                // Плоский чёрный корпус, серебряная волосяная рамка, строгие углы и уголковая насечка.
                var top = Painter.Mix(k.Card, Colors.White, strong ? 0.05 : 0.028);
                var bottom = Painter.Mix(k.Card, k.BgBottom, 0.55);
                var border = Color.FromArgb((byte)(strong ? 98 : 60), k.Text.R, k.Text.G, k.Text.B);
                p.RoundRect(Gradient(top, bottom, 90), Painter.Br(border), 1, x, y, w, h, radius);
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(Colors.White, 40)), 1),
                    new Point(x + radius + 3, y + 1.2), new Point(x + w - radius - 3, y + 1.2));
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(k.Accent, 225)), 1.7),
                    new Point(x + radius, y + 0.9), new Point(x + radius + Math.Min(34, w * 0.14), y + 0.9));
                if (large)
                {
                    var mark = Painter.Stroke(Painter.Br(A(k.Accent, 88)), 1);
                    p.Dc.DrawLine(mark, new Point(x + w - 12, y + h - 5), new Point(x + w - 5, y + h - 5));
                    p.Dc.DrawLine(mark, new Point(x + w - 5, y + h - 12), new Point(x + w - 5, y + h - 5));
                }
                break;
            }
            case StudioFlavor.Neon:
            {
                // Глянцевая плитка с двойным неоновым кантом и светящейся кромкой.
                var top = Painter.Mix(k.Card, accent, strong ? 0.22 : 0.13);
                var bottom = Painter.Mix(Painter.Mix(k.BgTop, k.Card, 0.35), k.Accent2, 0.05);
                var border = A(Painter.Mix(accent, Colors.White, 0.25), (byte)(strong ? 195 : 135));
                if (large)
                    p.RoundRect(null, Painter.Br(A(accent, (byte)(strong ? 72 : 40))), 2.6, x - 1, y - 1, w + 2, h + 2, radius + 1);
                p.RoundRect(Gradient(top, bottom, 90), Painter.Br(border), 1.2, x, y, w, h, radius);
                double lx1 = x + radius + 2, lx2 = x + w - radius - 2;
                p.Dc.DrawLine(Painter.Stroke(Gradient(A(accent, 235), A(k.Accent2, 190), 0), 2.0), new Point(lx1, y + 1.3), new Point(lx2, y + 1.3));
                if (large)
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(accent, 58)), 5), new Point(lx1, y + 1.3), new Point(lx1 + (lx2 - lx1) * 0.5, y + 1.3));
                break;
            }
            case StudioFlavor.Paper:
            {
                // Тёплая печатная карточка: мягкая тень, чёткая линейка и маленькая типографская метка.
                p.RoundRect(Painter.Br(Color.FromArgb((byte)(strong ? 24 : 15), 64, 48, 26)), null, 0, x + 0.8, y + 2.0, w, h, radius);
                var paperTop = Painter.Mix(Painter.Col(255, 253, 248), accent, strong ? 0.055 : 0.028);
                var paperBottom = Painter.Mix(Painter.Col(253, 250, 243), k.BgBottom, 0.35);
                var border = Color.FromArgb((byte)(strong ? 84 : 54), k.Text.R, k.Text.G, k.Text.B);
                p.RoundRect(Gradient(paperTop, paperBottom, 90), Painter.Br(border), 1, x, y, w, h, radius);
                double lineW = Math.Min(36, Math.Max(18, w * 0.16));
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(k.Accent), 2), new Point(x + radius + 1, y + 1.2), new Point(x + radius + 1 + lineW, y + 1.2));
                p.RoundRect(Painter.Br(k.Accent2), null, 0.6, x + radius + 1 + lineW + 4, y + 1.9, 4, 3, 0.8);
                if (large)
                {
                    var mark = Painter.Stroke(Painter.Br(Color.FromArgb(70, k.Text.R, k.Text.G, k.Text.B)), 1);
                    p.Dc.DrawLine(mark, new Point(x + w - 12, y + 9), new Point(x + w - 5, y + 9));
                    p.Dc.DrawLine(mark, new Point(x + w - 8.5, y + 5.5), new Point(x + w - 8.5, y + 12.5));
                }
                break;
            }
            case StudioFlavor.Midnight:
            {
                // Синий лёд: полупрозрачная плитка, светлая кромка и две маленькие звёздочки.
                var top = Painter.Mix(Painter.Mix(k.Card, k.Accent2, strong ? 0.14 : 0.08), k.BgTop, 0.15);
                var bottom = Painter.Mix(k.Card, k.BgBottom, 0.45);
                var border = A(Painter.Mix(k.CardBorder, k.Accent2, strong ? 0.5 : 0.3), (byte)(strong ? 112 : 82));
                p.RoundRect(Gradient(top, bottom, 90), Painter.Br(border), 1, x, y, w, h, radius);
                p.Dc.DrawLine(Painter.Stroke(Gradient(A(k.Text, 48), A(k.Text, 0), 0), 1),
                    new Point(x + radius + 4, y + 1.5), new Point(x + w - radius - 4, y + 1.5));
                var line = Gradient(A(accent, 235), A(k.Accent2, 0), 0);
                p.Dc.DrawLine(Painter.Stroke(line, 1.5), new Point(x + radius + 2, y + 1.2),
                    new Point(Math.Min(x + w - 10, x + radius + 2 + Math.Max(34, w * 0.4)), y + 1.2));
                if (large)
                {
                    p.Dc.DrawEllipse(Painter.Br(A(k.Text, 145)), null, new Point(x + w - 16, y + 6.5), 0.9, 0.9);
                    p.Dc.DrawEllipse(Painter.Br(A(k.Accent2, 150)), null, new Point(x + w - 10, y + 9.0), 0.65, 0.65);
                    Glow(p, x + w * 0.5, y + 2, w * 0.4, 22, k.Accent2, 12);
                }
                break;
            }
            case StudioFlavor.Ember:
            {
                // Ember: спокойная тёмная плитка, лёгкая примесь темы и тихая светлая волосяная рамка.
                double r = Math.Min(radius, 13);
                var top = Painter.Mix(Painter.Col(26, 29, 36), accent, 0.07);
                var mid = Painter.Col(20, 22, 27);
                var bottom = Painter.Col(15, 17, 21);
                var bg = new LinearGradientBrush
                {
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(top, 0),
                        new GradientStop(mid, 0.46),
                        new GradientStop(bottom, 1),
                    },
                    StartPoint = new Point(0.90, 0),
                    EndPoint = new Point(0.10, 1),
                };
                bg.Freeze();
                p.Dc.DrawRoundedRectangle(Painter.Br(Color.FromArgb(26, 0, 0, 0)), null, new Rect(x, y + 1.5, w, h), r, r);
                p.RoundRect(bg, Painter.Br(Color.FromArgb(17, 255, 255, 255)), 1, x, y, w, h, r);
                if (large)
                    p.Dc.DrawLine(Painter.Stroke(Painter.Br(Color.FromArgb(12, 255, 255, 255)), 1),
                        new Point(x + r + 1, y + 1.2), new Point(x + w - r - 1, y + 1.2));
                break;
            }
            default:
            {
                // Graphite: прохладное стекло, циановая кромка и картографические засечки.
                var top = Painter.Mix(k.Card, accent, strong ? 0.10 : 0.055);
                var bottom = Painter.Mix(k.Card, k.BgBottom, 0.58);
                var border = A(Painter.Mix(k.CardBorder, accent, strong ? 0.46 : 0.25), (byte)(strong ? 88 : 64));
                p.RoundRect(Gradient(top, bottom, 90), Painter.Br(border), 1, x, y, w, h, radius);
                p.Dc.DrawLine(Painter.Stroke(Gradient(A(k.Text, 34), A(k.Text, 0), 0), 1),
                    new Point(x + radius + 3, y + 1.2), new Point(x + w - radius - 3, y + 1.2));
                var line = Gradient(A(accent, 205), A(k.Accent2, 0), 0);
                p.Dc.DrawLine(Painter.Stroke(line, 1.3), new Point(x + radius + 2, y + 1.1),
                    new Point(Math.Min(x + w - 10, x + radius + 2 + Math.Max(30, w * 0.34)), y + 1.1));
                if (large)
                {
                    var mark = Painter.Stroke(Painter.Br(A(Painter.Mix(accent, k.Text, 0.25), 108)), 1);
                    p.Dc.DrawLine(mark, new Point(x + w - 13, y + h - 5), new Point(x + w - 5, y + h - 5));
                    p.Dc.DrawLine(mark, new Point(x + w - 5, y + h - 13), new Point(x + w - 5, y + h - 5));
                    p.Dc.DrawLine(mark, new Point(x + w - 9, y + h - 9), new Point(x + w - 5, y + h - 5));
                }
                break;
            }
        }
    }

    public static void Pill(Painter p, double x, double y, string text, Color accent, bool light, double size = 8.2, double h = 17, double padX = 6)
    {
        var tf = p.MakeText(text, size, Painter.Br(accent), FontWeights.Bold, "Segoe UI");
        double w = Math.Min(90, tf.Width + padX * 2);
        p.RoundRect(Painter.Br(A(accent, (byte)(light ? 26 : 34))), Painter.Br(A(accent, (byte)(light ? 95 : 105))), 1, x, y, w, h, Math.Min(6, h / 2));
        p.DrawText(text, x + padX, y + (h - size * 1.32) / 2, size, Painter.Br(light ? Painter.Mix(accent, Colors.Black, 0.18) : Painter.Mix(accent, Colors.White, 0.38)), FontWeights.Bold, "Segoe UI", w - padX * 2);
    }

    public static double FitSize(Painter p, string text, double maxWidth, double maxSize, double minSize, FontWeight weight, string family)
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0) return maxSize;
        double size = maxSize;
        while (size > minSize)
        {
            var ft = p.MakeText(text, size, Painter.Br(Colors.White), weight, family);
            if (ft.Width <= maxWidth) break;
            size -= Math.Max(0.35, size * 0.045);
        }
        return Math.Max(minSize, size);
    }

    public static void Bar(Painter p, double x, double y, double w, double h, double fraction, Color from, Color to, Color track)
    {
        p.RoundRect(Painter.Br(track), null, 0, x, y, w, h, h / 2);
        double fw = Math.Max(h, w * Math.Clamp(fraction, 0, 1));
        if (fraction <= 0) fw = 0;
        if (fw > 0.1) p.RoundRect(Gradient(from, to, 0), null, 0, x, y, Math.Min(w, fw), h, h / 2);
    }

    public static void DrawButton(Painter p, double x, double y, double s, Color accent, Color accent2, bool light, StudioGlyph glyph, StudioFlavor flavor = StudioFlavor.Graphite, bool on = true)
    {
        byte bgA = (byte)(light ? 26 : 40), bgB = (byte)(light ? 18 : 28), lineA = (byte)(light ? 120 : 125);
        if (!on) { bgA = (byte)(light ? 14 : 22); bgB = (byte)(light ? 10 : 16); lineA = (byte)(light ? 80 : 92); }
        Color icon = light ? Painter.Mix(accent2, Colors.Black, 0.2) : Painter.Mix(accent2, Colors.White, 0.28);
        double radius = s * 0.32;
        switch (flavor)
        {
            case StudioFlavor.Obsidian:
                p.RoundRect(Painter.Br(Color.FromArgb((byte)(on ? 236 : 160), 13, 16, 21)),
                    Painter.Br(A(accent2, (byte)(on ? 150 : 82))), 1, x, y, s, s, s * 0.12);
                icon = A(Painter.Mix(accent2, Colors.White, 0.12), (byte)(on ? 245 : 120));
                radius = s * 0.12;
                break;
            case StudioFlavor.Neon:
                p.RoundRect(null, Painter.Br(A(accent, (byte)(on ? 70 : 30))), 3, x - 0.6, y - 0.6, s + 1.2, s + 1.2, s * 0.30);
                p.RoundRect(Gradient(A(accent2, (byte)(on ? 98 : 30)), A(accent, (byte)(on ? 78 : 24)), 45),
                    Painter.Br(A(accent, (byte)(on ? 215 : 85))), 1.2, x, y, s, s, s * 0.30);
                icon = A(Painter.Mix(Colors.White, accent2, 0.25), (byte)(on ? 255 : 135));
                radius = s * 0.30;
                break;
            case StudioFlavor.Paper:
                p.RoundRect(Painter.Br(Color.FromArgb((byte)(on ? 22 : 10), 64, 48, 26)), null, 0, x + 0.5, y + 1.4, s, s, s * 0.36);
                p.RoundRect(Painter.Br(Color.FromArgb((byte)(on ? 246 : 170), 255, 253, 248)),
                    Painter.Br(A(Painter.Mix(accent2, Colors.Black, 0.1), (byte)(on ? 125 : 70))), 1, x, y, s, s, s * 0.36);
                icon = A(Painter.Mix(accent2, Colors.Black, 0.24), (byte)(on ? 255 : 120));
                radius = s * 0.36;
                break;
            case StudioFlavor.Midnight:
                p.RoundRect(Gradient(A(Painter.Mix(Painter.Col(10, 23, 48), accent2, 0.22), (byte)(on ? 244 : 160)),
                    A(Painter.Mix(Painter.Col(8, 17, 38), accent, 0.16), (byte)(on ? 240 : 150)), 45),
                    Painter.Br(A(Painter.Mix(accent2, Colors.White, 0.25), (byte)(on ? 130 : 62))), 1, x, y, s, s, s * 0.42);
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(Colors.White, (byte)(on ? 46 : 18))), 1),
                    new Point(x + s * 0.3, y + 1.2), new Point(x + s * 0.7, y + 1.2));
                icon = A(Painter.Mix(accent2, Colors.White, 0.35), (byte)(on ? 250 : 125));
                radius = s * 0.42;
                break;
            case StudioFlavor.Ember:
                p.RoundRect(Painter.Br(Color.FromArgb((byte)(on ? 242 : 150), 30, 31, 36)),
                    Painter.Br(Color.FromArgb((byte)(on ? 20 : 12), 255, 255, 255)), 1, x, y, s, s, s * 0.33);
                icon = A(Painter.Col(207, 200, 189), (byte)(on ? 225 : 110));
                radius = s * 0.33;
                break;
            default:
                p.RoundRect(Gradient(A(accent2, bgA), A(accent, bgB), 45),
                    Painter.Br(A(accent2, lineA)), 1, x, y, s, s, s * 0.32);
                break;
        }
        var stroke = Painter.Stroke(Painter.Br(icon), Math.Max(1.45, s * 0.055));
        double cx = x + s / 2, cy = y + s / 2, r = s * 0.155;
        if (glyph == StudioGlyph.Center)
        {
            // Значок центра управления: четыре компактные плитки 2×2.
            double q = s * 0.105, gap = s * 0.045;
            for (int ix = 0; ix < 2; ix++)
                for (int iy = 0; iy < 2; iy++)
                    p.RoundRect(Painter.Br(icon), null, 0.8,
                        cx - q - gap / 2 + ix * (q + gap), cy - q - gap / 2 + iy * (q + gap), q, q, Math.Max(1.4, s * 0.045));
        }
        else if (glyph == StudioGlyph.Battery)
        {
            // Батарея как переключатель: выключенное состояние — контур без сегментов.
            double bw = s * 0.40, bh = s * 0.22, nub = s * 0.055;
            var body = Painter.Stroke(Painter.Br(icon), Math.Max(1.2, s * 0.048));
            p.Dc.DrawRoundedRectangle(null, body, new Rect(cx - bw / 2, cy - bh / 2, bw - nub, bh), bh * 0.28, bh * 0.28);
            p.Dc.DrawRoundedRectangle(Painter.Br(icon), null,
                new Rect(cx - bw / 2 + bw - nub + 0.8, cy - bh * 0.2, nub, bh * 0.4), nub * 0.4, nub * 0.4);
            if (on)
            {
                double fillW = (bw - nub) * 0.56;
                p.RoundRect(Painter.Br(icon), null, bh * 0.16,
                    cx - bw / 2 + bh * 0.22, cy - bh * 0.24, fillW, bh * 0.48, bh * 0.16);
            }
        }
        else if (glyph == StudioGlyph.Hide)
            p.Dc.DrawLine(stroke, new Point(cx - r, cy), new Point(cx + r, cy));
        else
        {
            bool up = glyph == StudioGlyph.Up;
            double edgeY = cy + (up ? r * 0.52 : -r * 0.52);
            double middleY = cy + (up ? -r * 0.58 : r * 0.58);
            p.Dc.DrawLine(stroke, new Point(cx - r, edgeY), new Point(cx, middleY));
            p.Dc.DrawLine(stroke, new Point(cx, middleY), new Point(cx + r, edgeY));
        }
    }

    public static StudioHeader Header(Painter p, StudioLook k, double w, double h, SensorSnapshot s, AppSettings cfg, bool compact = false)
    {
        bool small = compact || h < 170 || w < 340;
        double pad = compact ? Math.Clamp(w * 0.03, 8, 16) : Math.Clamp(w * 0.038, 8, 22);
        // В компактной полоске кнопки чуть меньше: место нужно обязательным часам и заряду.
        // На узкой полоске кнопки дополнительно сжимаются, чтобы не отнимать ширину у показателей.
        double bs = compact ? Math.Clamp(Math.Min(h * 0.50, w * 0.058), 21, 28) : (small ? 24 : 30);
        double top = compact ? (h - bs) / 2 : (small ? 5 : 10);
        double bottom = compact ? 0 : (small ? 8 : 11);
        double right = w - pad;
        Rect? hide = null;
        Rect toggle;
        double bx = right - bs;
        // Кнопка центра управления — крайняя справа (ближе всего к краю окна).
        Rect? center = new Rect(bx, top, bs, bs);
        DrawButton(p, bx, top, bs, k.Accent, k.Accent2, k.Light, StudioGlyph.Center, k.Flavor);
        // В компактной полоске рядом — переключатель отображения батареи HID.
        Rect? battery = null;
        if (compact)
        {
            bx -= bs + 3;
            battery = new Rect(bx, top, bs, bs);
            DrawButton(p, bx, top, bs, k.Accent2, k.Accent, k.Light, StudioGlyph.Battery, k.Flavor, cfg.ShowHidBattery);
        }
        bx -= bs + (compact ? 3 : 6);
        toggle = new Rect(bx, top, bs, bs);
        // Стрелка показывает действие: из обычного окна сворачиваем в полоску (вверх),
        // из полоски разворачиваем обратно в окно (вниз).
        DrawButton(p, bx, top, bs, k.Accent2, k.Accent, k.Light, compact ? StudioGlyph.Down : StudioGlyph.Up, k.Flavor);
        bx -= bs + (compact ? 4 : 6);
        if (cfg.HideTongueEnabled)
        {
            hide = new Rect(bx, top, bs, bs);
            DrawButton(p, bx, top, bs, k.Accent, k.Accent2, k.Light, StudioGlyph.Hide, k.Flavor);
        }

        // В развёрнутом виде иконка заметно крупнее кнопок: появившаяся строка часов и заряда
        // освободила место в шапке, и логотип больше не обязан равняться высоте кнопки.
        // В развёрнутом виде знак чуть меньше и с запасом от верхнего края, а не вплотную к нему.
        double logo = compact ? Math.Clamp(h * 0.57, 25, 34) : (small ? 32 : 42);
        double x = pad;
        // В обычном режиме название тоже уступает место датчикам на очень узком окне,
        // а в компактной полоске исчезает первым при сужении ниже естественной ширины.
        var batteries = !cfg.ShowHidBattery ? new List<WirelessBatteryInfo>() : s.WirelessBatteries.Where(b => b.ReportsLevel)
            .OrderByDescending(b => string.Equals(b.DeviceKind, "mouse", StringComparison.OrdinalIgnoreCase)).Take(3).ToList();
        // Бренд уступает место только тогда, когда реально не помещается: в компактной
        // полоске — при нескольких HID-устройствах или на узкой ширине, в развёрнутом окне —
        // когда для логотипа и названия уже нет места между краем и кнопками.
        bool showBrand = compact ? (w >= 560 && batteries.Count <= 1) : w >= 210;
        double brandRight = 0;
        double brandBottom = 0;
        const double clockW = 60;
        if (showBrand)
        {
            string hint = WidgetTheme.ClickThroughHint(cfg);
            // Бренд держим в верхней строке, как и кнопки: строка часов и заряда живёт ниже,
            // и подпись под названием не должна с ней пересекаться даже на узком окне.
            double logoY = compact ? top + (bs - logo) / 2 : top + (small ? 3 : 6);
            double ly0 = logoY;
            brandBottom = ly0 + logo + (small ? 5 : 7);
            // Знак PulseEye в палитре текущего оформления — вертикаль, горизонталь и полоска рисуют один знак.
            BrandMark.Draw(p, x, ly0, logo, BrandPalette.For(k));

            double tx = x + logo + (small ? 7 : 9);
            double titleSize = compact ? 15.4 : (small ? 13.4 : 16.6);
            // Над подписью название приподнято: иначе хвосты «y» и «p» касаются её, особенно у иероглифов.
            bool lift = compact ? hint.Length > 0 : true;
            double titleY = top + (bs - titleSize * 1.34) / 2 - (!lift ? 0.5 : compact ? 5 : small ? 2 : 3.2);
            double titleW = p.DrawText(k.Title, tx, titleY, titleSize, Painter.Br(k.Text), FontWeights.Bold, "Segoe UI", Math.Max(12, bx - 6 - tx));
            if (compact)
            {
                // В компактной полоске под названием остаётся только практичная подсказка горячих клавиш.
                double subW = hint.Length == 0 ? 0 : p.DrawText(hint, tx + 0.5, titleY + 19.8, 6.75, Painter.Br(A(k.Muted, 225)), FontWeights.SemiBold, "Segoe UI", Math.Max(20, bx - 46 - tx));
                brandRight = tx + Math.Max(titleW, subW);
            }
            else
            {
                // Подпись под названием (дизайн + горячая клавиша) больше не конкурирует с
                // строкой часов и заряда: та живёт ниже, поэтому подпись показывается всегда,
                // пока хватает ширины до кнопок, и лишь плавно уменьшается.
                string full = WidgetTheme.HeaderSubtitleWithHint(k.Subtitle, cfg);
                string shortSub = Loc.T(k.Subtitle);
                // Запасной вариант на узком окне: оставляем название дизайна и горячую клавишу,
                // жертвуя только пояснением «Клик-сквозь». Подсказка не должна исчезать вместе с ним.
                string withKey = cfg.HotkeysEnabled && cfg.HotkeyClickThrough.Length > 0
                    ? shortSub + "  ·  " + cfg.HotkeyClickThrough : shortSub;
                string keyOnly = cfg.HotkeysEnabled && cfg.HotkeyClickThrough.Length > 0
                    ? cfg.HotkeyClickThrough : shortSub;
                // Часы и заряд живут ниже, на собственной строке, поэтому подпись под названием
                // не должна упираться в них: ей достаточно не заходить под верхние кнопки.
                double subMax = bx - 6 - tx;
                string? drawn = null;
                double fitFloor = 6.0;
                if (subMax >= 30)
                {
                    foreach (var cand in new[] { full, withKey })
                    {
                        if (cand.Length > 0 && p.MakeText(cand, 6.0, Painter.Br(Colors.White), FontWeights.SemiBold, "Segoe UI").Width <= subMax)
                        {
                            drawn = cand;
                            break;
                        }
                    }
                    if (drawn == null)
                    {
                        // Последний шанс: чуть более мелкий шрифт, но название и горячая клавиша на месте.
                        fitFloor = 5.4;
                        foreach (var cand in new[] { withKey, full, keyOnly })
                        {
                            if (cand.Length > 0 && p.MakeText(cand, fitFloor, Painter.Br(Colors.White), FontWeights.SemiBold, "Segoe UI").Width <= subMax)
                            {
                                drawn = cand;
                                break;
                            }
                        }
                    }
                    if (drawn == null)
                    {
                        // Совсем узкое окно: оставляем хотя бы само сочетание горячих клавиш.
                        fitFloor = 4.7;
                        foreach (var cand in new[] { keyOnly, shortSub })
                        {
                            if (cand.Length > 0 && p.MakeText(cand, fitFloor, Painter.Br(Colors.White), FontWeights.SemiBold, "Segoe UI").Width <= subMax)
                            {
                                drawn = cand;
                                break;
                            }
                        }
                    }
                }
                double sw = 0;
                if (drawn != null)
                {
                    double subSize = FitSize(p, drawn, subMax, small ? 6.9 : 7.7, fitFloor, FontWeights.SemiBold, "Segoe UI");
                    sw = p.DrawText(drawn, tx + 0.5, top + (small ? 19.8 : 22.2), subSize,
                        Painter.Br(A(k.Muted, 225)), FontWeights.SemiBold, "Segoe UI", subMax);
                }
                brandRight = tx + Math.Max(titleW, sw);
            }
        }
        double rightLimit = bx - (compact ? 6 : 9);
        // В компактной полоске батарея и часы резервируются отдельными обязательными слотами
        // в StudioCompact; здесь остаётся только бренд и кнопки.
        if (compact)
            return new StudioHeader(toggle, hide, center, top, bs, pad, bottom, top + bs, brandRight, battery);

        // Развёрнутый вид: заряд и часы живут на собственной строке под названием и кнопками.
        // Они больше не конкурируют за место в первой строке и не пропадают при сужении окна.
        bool anyTail = cfg.ShowClock || (cfg.ShowHidBattery && batteries.Count > 0);
        if (!anyTail)
            return new StudioHeader(toggle, hide, center, top, bs, pad, bottom,
                Math.Max(top + bs + (small ? 7 : 10), brandBottom), brandRight);
        double rowTop = top + bs + (small ? 9 : 6);
        double chipH = 21;
        double cy = rowTop + chipH / 2;
        double tailRight = right;
        if (cfg.ShowClock)
        {
            double clockX = tailRight - clockW;
            string clock = s.Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            p.RoundRect(Gradient(A(k.Accent2, (byte)(k.Light ? 24 : 30)), A(k.Accent, (byte)(k.Light ? 18 : 24)), 25),
                Painter.Br(A(k.Accent, (byte)(k.Light ? 135 : 125))), 1, clockX, cy - chipH / 2, clockW, chipH, 6.5);
            p.DrawTextCentered(clock, clockX + clockW / 2, cy - 7.2, 10.2, Painter.Br(k.Text), FontWeights.Bold, "Bahnschrift");
            tailRight = clockX - 8;
        }
        if (cfg.ShowHidBattery && batteries.Count > 0)
        {
            if (batteries.Count > 1)
            {
                // Группа заряда прижата к правому краю; часы (если включены) лежат ещё правее.
                // Мышь имеет приоритет и рисуется первой у правой границы группы.
                double groupRight = tailRight;
                var ordered = batteries.OrderByDescending(b => string.Equals(b.DeviceKind, "mouse", StringComparison.OrdinalIgnoreCase)).ToList();
                double groupW = ordered.Count * 40 + (ordered.Count - 1) * 4;
                double gx = Math.Max(pad, groupRight - groupW);
                foreach (var device in ordered)
                {
                    var pct = device.Percent ?? 0;
                    Color tone = pct <= 15 ? Color.FromRgb(248, 113, 113) : pct <= 30 ? Color.FromRgb(251, 191, 36) : k.Tone(4);
                    if (k.Light) tone = Painter.Mix(tone, Colors.Black, 0.28);
                    DrawDeviceIcon(p, device.DeviceKind, tone, gx + 6.5, cy);
                    p.DrawText(pct + "%", gx + 16, cy - 5.6, 9.4, Painter.Br(k.Text), FontWeights.Bold, k.Num);
                    gx += 44;
                }
            }
            else
            {
                double hw = 56, hh = 21;
                foreach (var device in batteries)
                {
                    double cx = Math.Max(pad, tailRight - hw);
                    var pct = device.Percent ?? 0;
                    Color bc = pct <= 15 ? Color.FromRgb(248, 113, 113) : pct <= 30 ? Color.FromRgb(251, 191, 36) : k.Tone(4);
                    if (k.Light) bc = Painter.Mix(bc, Colors.Black, 0.28);
                    p.RoundRect(Gradient(A(bc, (byte)(k.Light ? 34 : 42)), A(k.BgTop, (byte)(k.Light ? 18 : 58)), 25),
                        Painter.Br(A(bc, (byte)(k.Light ? 150 : 165))), 1, cx, cy - hh / 2, hw, hh, 6.5);
                    DrawDeviceIcon(p, device.DeviceKind, bc, cx + 14.5, cy);
                    p.DrawText(pct + "%", cx + 24, cy - 5.4, 9.6, Painter.Br(k.Text), FontWeights.Bold, k.Num);
                }
            }
        }
        double contentTop = Math.Max(rowTop + chipH + (small ? 6 : 8), brandBottom);
        HeaderRule(p, k, pad, w - pad, contentTop - 3.2);
        return new StudioHeader(toggle, hide, center, top, bs, pad, bottom, contentTop, brandRight);
    }

    /// <summary>Рисует строку текста с разрядкой (как в макете Ember), по символам.</summary>
    public static double Tracked(Painter p, string text, double x, double y, double size, Color color, FontWeight weight,
        string family, double tracking, double maxWidth = 0)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var brushes = Painter.Br(color);
        double total = 0;
        var widths = new double[text.Length];
        for (int i = 0; i < text.Length; i++)
        {
            var ft = p.MakeText(text[i].ToString(), size, brushes, weight, family);
            widths[i] = ft.Width;
            total += widths[i] + (i > 0 ? tracking : 0);
        }
        if (maxWidth > 0 && total > maxWidth)
            return p.DrawText(text, x, y, size, brushes, weight, family, maxWidth);
        double cx = x;
        for (int i = 0; i < text.Length; i++)
        {
            p.DrawText(text[i].ToString(), cx, y, size, brushes, weight, family);
            cx += widths[i] + tracking;
        }
        return total;
    }

    /// <summary>Шапка вертикального виджета в стиле Ember: знак, название, единая строка HID и часов.</summary>
    public static StudioHeader HtmlHeader(Painter p, StudioLook k, double w, double h, SensorSnapshot s, AppSettings cfg)
    {
        double pad = w < 310 ? 9 : 11;
        double bs = w < 310 ? 26 : 30;
        double top = w < 310 ? 8 : 10;
        double right = w - pad;
        double bx = right - bs;
        Rect? center = new Rect(bx, top, bs, bs);
        DrawButton(p, bx, top, bs, k.Accent, k.Accent2, k.Light, StudioGlyph.Center, k.Flavor);
        bx -= bs + 5;
        var toggle = new Rect(bx, top, bs, bs);
        DrawButton(p, bx, top, bs, k.Accent2, k.Accent, k.Light, StudioGlyph.Up, k.Flavor);
        bx -= bs + 5;
        Rect? hide = null;
        if (cfg.HideTongueEnabled)
        {
            hide = new Rect(bx, top, bs, bs);
            DrawButton(p, bx, top, bs, k.Accent, k.Accent2, k.Light, StudioGlyph.Hide, k.Flavor);
            bx -= bs + 5;
        }

        double logo = w < 310 ? 32 : 38;
        double logoY = top + 1;
        BrandMark.Draw(p, pad, logoY, logo, BrandPalette.For(k));
        double tx = pad + logo + 10;
        double titleSize = w < 310 ? 15 : 16.5;
        double titleW = p.DrawText(k.Title, tx, top + 0.8, titleSize, Painter.Br(k.Text), FontWeights.Bold, "Segoe UI", Math.Max(10, bx - 6 - tx));
        string sub = Loc.T(k.Subtitle ?? "").ToUpper(Loc.Culture);
        string key = cfg.HotkeysEnabled && cfg.HotkeyClickThrough.Length > 0 ? cfg.HotkeyClickThrough : "";
        double subMax = Math.Max(10, bx - 6 - tx);
        double subSize = w < 310 ? 7.4 : 8.2;
        // Подпись рисуем цельной строкой (не по буквам): так она корректно читается
        // тестами и не теряет горячую клавишу даже на самом узком окне.
        string subDrawn = sub;
        if (key.Length > 0)
        {
            string withKey = sub + "  ·  " + key;
            if (p.MakeText(withKey, 5.6, Painter.Br(Colors.White), FontWeights.SemiBold, "Segoe UI").Width <= subMax) subDrawn = withKey;
            else if (p.MakeText(key, 5.6, Painter.Br(Colors.White), FontWeights.SemiBold, "Segoe UI").Width <= subMax) subDrawn = key;
        }
        double subW = p.DrawText(subDrawn, tx + 0.6, top + 24.0,
            FitSize(p, subDrawn, subMax, subSize, 5.0, FontWeights.SemiBold, "Segoe UI"),
            Painter.Br(A(k.Muted, 235)), FontWeights.SemiBold, "Segoe UI", subMax);
        double brandRight = tx + Math.Max(titleW, subW);
        double brandBottom = logoY + logo;

        bool anyTail = cfg.ShowClock || (cfg.ShowHidBattery && s.WirelessBatteries.Any(b => b.ReportsLevel));
        if (!anyTail)
        {
            double ct0 = brandBottom + 8;
            return new StudioHeader(toggle, hide, center, top, bs, pad, 12, ct0, brandRight);
        }

        double stripTop = brandBottom + 8;
        double stripH = 20;
        Color stripBg = k.Light ? Colors.Black : Colors.White;
        p.RoundRect(Painter.Br(A(stripBg, k.Light ? (byte)7 : (byte)7)), Painter.Br(A(stripBg, k.Light ? (byte)20 : (byte)12)), 1,
            pad, stripTop, w - 2 * pad, stripH, 9);
        double cy = stripTop + stripH / 2;
        double hx = pad + 9;

        // Часы справа: иконка + время, цвет текста мягко-янтарный в тёмной теме.
        string clock = s.Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        Color clockColor = k.Light ? k.Text : Color.FromRgb(216, 204, 184);
        var clockProbe = p.MakeText(clock, 11, Painter.Br(clockColor), FontWeights.Medium, k.Num);
        double clockRight = w - pad - 9;
        double clockTextX = clockRight - clockProbe.Width;
        if (cfg.ShowClock)
        {
            double ccx = clockTextX - 12, ccy = cy;
            var cpen = Painter.Stroke(Painter.Br(A(k.Muted, 195)), 1.05);
            p.Dc.DrawEllipse(null, cpen, new Point(ccx, ccy), 4.2, 4.2);
            p.Dc.DrawLine(cpen, new Point(ccx, ccy), new Point(ccx, ccy - 2.4));
            p.Dc.DrawLine(cpen, new Point(ccx, ccy), new Point(ccx + 2.0, ccy + 0.7));
            p.DrawText(clock, clockTextX, cy - 7.3, 11, Painter.Br(clockColor), FontWeights.Medium, k.Num);
        }
        double hidLimit = cfg.ShowClock ? clockTextX - 26 : w - pad - 9;
        if (cfg.ShowHidBattery)
        {
            var batteries = s.WirelessBatteries.Where(b => b.ReportsLevel)
                .OrderByDescending(b => string.Equals(b.DeviceKind, "mouse", StringComparison.OrdinalIgnoreCase)).Take(3).ToList();
            foreach (var device in batteries)
            {
                var pct = device.Percent ?? 0;
                Color tone = pct <= 15 ? k.Bad : pct <= 30 ? k.Warn : k.Text;
                string label = device.DeviceKind.ToLowerInvariant() switch
                {
                    "mouse" => Loc.T("Мышь").ToLower(Loc.Culture),
                    "keyboard" => Loc.T("Клавиатура").ToLower(Loc.Culture),
                    "headset" => Loc.T("Гарнитура").ToLower(Loc.Culture),
                    _ => device.Name,
                };
                string num = Fmt.N(pct) + "%";
                var labelProbe = p.MakeText(label, 9.5, Painter.Br(k.Muted), FontWeights.Normal, "Segoe UI");
                var numProbe = p.MakeText(num, 11, Painter.Br(tone), FontWeights.SemiBold, k.Num);
                double itemW = 13 + 4 + numProbe.Width + 4 + labelProbe.Width;
                if (hx + itemW > hidLimit) break;
                DrawDeviceIcon(p, device.DeviceKind, A(k.Muted, 210), hx + 6, cy);
                p.DrawText(num, hx + 17, cy - 7.2, 11, Painter.Br(tone), FontWeights.SemiBold, k.Num);
                p.DrawText(label, hx + 17 + numProbe.Width + 4, cy - 6.0, 9.5, Painter.Br(k.Muted), FontWeights.Normal, "Segoe UI");
                hx += itemW + 12;
            }
        }

        double contentTop = stripTop + stripH + 7;
        return new StudioHeader(toggle, hide, center, top, bs, pad, 12, contentTop, brandRight);
    }

    // Линия-водораздел под шапкой: общий ритм, но своя фактура у каждого дизайна.
    private static void HeaderRule(Painter p, StudioLook k, double x1, double x2, double y)
    {
        double len = x2 - x1;
        if (len < 40) return;
        switch (k.Flavor)
        {
            case StudioFlavor.Obsidian:
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(k.Text, 46)), 1), new Point(x1, y), new Point(x2, y));
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(k.Accent, 170)), 1.6), new Point(x1, y), new Point(x1 + 26, y));
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(k.Accent, 170)), 1.6), new Point(x2 - 26, y), new Point(x2, y));
                break;
            case StudioFlavor.Neon:
                p.Dc.DrawLine(Painter.Stroke(Gradient(A(k.Accent, 0), A(k.Accent2, 180), 0), 1.4),
                    new Point(x1, y), new Point(x1 + len * 0.45, y));
                p.Dc.DrawLine(Painter.Stroke(Gradient(A(k.Accent, 180), A(k.Accent2, 0), 0), 1.4),
                    new Point(x1 + len * 0.55, y), new Point(x2, y));
                p.Dc.DrawEllipse(Painter.Br(A(k.Accent2, 210)), null, new Point(x1 + len * 0.5, y), 1.5, 1.5);
                break;
            case StudioFlavor.Paper:
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(Color.FromArgb(58, k.Text.R, k.Text.G, k.Text.B)), 1.1),
                    new Point(x1, y), new Point(x2, y));
                p.RoundRect(Painter.Br(k.Accent), null, 0.6, x1, y - 1.1, 26, 2.2, 1);
                p.RoundRect(Painter.Br(k.Accent2), null, 0.6, x1 + 30, y - 1.1, 8, 2.2, 1);
                break;
            case StudioFlavor.Midnight:
                p.Dc.DrawLine(Painter.Stroke(Gradient(A(k.Accent2, 0), A(k.Text, 62), 0), 1), new Point(x1, y), new Point(x2, y));
                p.Dc.DrawLine(Painter.Stroke(Gradient(A(k.Accent2, 0), A(k.Accent2, 170), 0), 1.5),
                    new Point(x1, y), new Point(x1 + len * 0.35, y));
                p.Dc.DrawEllipse(Painter.Br(A(k.Accent2, 210)), null, new Point(x1 + 4, y), 1.2, 1.2);
                p.Dc.DrawEllipse(Painter.Br(A(k.Text, 170)), null, new Point(x1 + len * 0.35 + 5, y), 0.8, 0.8);
                break;
            case StudioFlavor.Ember:
                p.Dc.DrawLine(Painter.Stroke(Gradient(A(k.Accent, 0), A(k.Accent, 95), 0), 1),
                    new Point(x1, y), new Point(x2, y));
                p.Dc.DrawLine(Painter.Stroke(Gradient(A(k.Accent, 210), A(k.Accent2, 0), 0), 1.6),
                    new Point(x1, y), new Point(x1 + len * 0.4, y));
                p.Dc.DrawEllipse(Painter.Br(A(k.Accent, 220)), null, new Point(x1 + 3, y), 1.4, 1.4);
                break;
            default:
                p.Dc.DrawLine(Painter.Stroke(Gradient(A(k.Accent, 0), A(k.Accent, 70), 0), 1),
                    new Point(x1, y), new Point(x2, y));
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(k.Accent, 195)), 1.4),
                    new Point(x1, y), new Point(x1 + Math.Min(44, len * 0.12), y));
                p.Dc.DrawLine(Painter.Stroke(Painter.Br(A(k.Accent2, 130)), 1.4),
                    new Point(x1 + Math.Min(44, len * 0.12) + 6, y), new Point(x1 + Math.Min(44, len * 0.12) + 15, y));
                break;
        }
    }

    internal static void DrawDeviceIcon(Painter p, string kind, Color c, double cx, double cy)
    {
        var pen = Painter.Stroke(Painter.Br(c), 1.25);
        if (kind == "keyboard")
        {
            p.Dc.DrawRoundedRectangle(null, pen, new Rect(cx - 8, cy - 5, 16, 10), 2, 2);
            for (int row = 0; row < 2; row++)
                for (int i = 0; i < 4; i++)
                    p.RoundRect(Painter.Br(c), null, 0.7, cx - 5.5 + i * 3.1, cy - 3 + row * 3.1, 1.8, 1.6, 0.5);
            return;
        }
        if (kind == "gamepad")
        {
            p.Dc.DrawRoundedRectangle(null, pen, new Rect(cx - 8, cy - 4.5, 16, 9), 4, 4);
            p.Dc.DrawLine(pen, new Point(cx - 5, cy), new Point(cx - 2, cy));
            p.Dc.DrawLine(pen, new Point(cx - 3.5, cy - 1.5), new Point(cx - 3.5, cy + 1.5));
            p.Dc.DrawEllipse(Painter.Br(c), null, new Point(cx + 3.2, cy - 1.1), 1.0, 1.0);
            p.Dc.DrawEllipse(Painter.Br(c), null, new Point(cx + 5.0, cy + 0.9), 1.0, 1.0);
            return;
        }
        if (kind == "headphones")
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(new Point(cx - 6.5, cy + 5), false, false);
                ctx.BezierTo(new Point(cx - 6.5, cy - 9), new Point(cx + 6.5, cy - 9), new Point(cx + 6.5, cy + 5), true, true);
            }
            g.Freeze(); p.Dc.DrawGeometry(null, pen, g);
            p.RoundRect(Painter.Br(c), null, 1.5, cx - 8.5, cy + 0.5, 3.5, 6, 1.5);
            p.RoundRect(Painter.Br(c), null, 1.5, cx + 5, cy + 0.5, 3.5, 6, 1.5);
            return;
        }
        p.Dc.DrawRoundedRectangle(null, pen, new Rect(cx - 4, cy - 6.5, 8, 13), 4, 4);
        p.Dc.DrawLine(Painter.Stroke(Painter.Br(c), 1), new Point(cx, cy - 4.5), new Point(cx, cy - 1.8));
    }

    public static void Dots(Painter p, double cx, double cy, double w, Color accent, Color accent2)
    {
        for (int i = 0; i < 3; i++)
        {
            var c = Painter.Mix(accent, accent2, i / 2.0);
            p.Dc.DrawEllipse(Painter.Br(A(c, (byte)(220 - i * 55))), null, new Point(cx - 6 + i * 6, cy), 1.6, 1.6);
        }
    }
}

internal enum StudioGlyph { Up, Down, Hide, Center, Battery }

/// <summary>Визуальный характер дизайна: переносится на карточки, кнопки, фон и мини-полоску.</summary>
internal enum StudioFlavor { Graphite, Obsidian, Neon, Paper, Midnight, Ember }
