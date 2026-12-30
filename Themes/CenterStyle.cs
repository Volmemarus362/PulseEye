using System.Windows;
using System.Windows.Media;

namespace PulseEye.Themes;

/// <summary>Палитра центра управления из HTML-макета (6 дизайнов).</summary>
internal sealed class CenterThemeSpec
{
    public string Id = "", Name = "", Desc = "";
    public bool Light;
    public Color Bg, Panel, Panel2, Panel3, Ink, Ink2, Muted, Accent, Accent2, OnAccent, Good, Warn, Bad, Info;
    public Color MarkA, MarkB, MarkIris, MarkPulse;
    public double LineA = 0.065, LineStrongA = 0.13, AccentSoftA = 0.12, WarnSoftA = 0.07, WarnBorderA = 0.30, ChartGridA = 0.06, CurveFillA = 0.10;
}

/// <summary>
/// Стиль центра управления: один набор общих кистей, которые меняются на лету.
/// Выбирается в настройках (как «Дизайн» в HTML-макете); виджет оформляется своей темой.
/// </summary>
internal static class CenterStyle
{
    public const string DefaultId = "ember";

    private static Color H(string hex) => (Color)ColorConverter.ConvertFromString(hex)!;

    private static CenterThemeSpec Make(string id, string name, string desc, bool light,
        string bg, string panel, string panel2, string panel3, string ink, string ink2, string muted,
        string accent, string accent2, string onAccent, string good, string warn, string bad, string info,
        string markA, string markB, string markIris, string markPulse,
        double lineA = 0.065, double strongA = 0.13, double accentSoftA = 0.12, double curveA = 0.10) => new()
    {
        Id = id, Name = name, Desc = desc, Light = light,
        Bg = H(bg), Panel = H(panel), Panel2 = H(panel2), Panel3 = H(panel3),
        Ink = H(ink), Ink2 = H(ink2), Muted = H(muted),
        Accent = H(accent), Accent2 = H(accent2), OnAccent = H(onAccent),
        Good = H(good), Warn = H(warn), Bad = H(bad), Info = H(info),
        MarkA = H(markA), MarkB = H(markB), MarkIris = H(markIris), MarkPulse = H(markPulse),
        LineA = lineA, LineStrongA = strongA, AccentSoftA = accentSoftA, CurveFillA = curveA,
    };

    public static readonly IReadOnlyList<CenterThemeSpec> All = new[]
    {
        Make("graphite", "Graphite", "Тёмный минимализм · неоновый циан", false,
            "#0b0e13", "#12161d", "#181d26", "#222a36", "#e9f0f8", "#b6c4d4", "#7e8ea1",
            "#38bdf8", "#818cf8", "#04121c", "#5cd68d", "#fbbf24", "#f87171", "#60a5fa",
            "#38bdf8", "#818cf8", "#10224a", "#ffcb5c"),
        Make("obsidian", "Obsidian", "Угольно-чёрный · холодное серебро", false,
            "#060709", "#0f1114", "#15181d", "#1e2229", "#f2f4f7", "#bfc6d1", "#7d8694",
            "#e9eef6", "#b9c4d6", "#0b0d11", "#7cdb9d", "#ffc35c", "#ff7e7e", "#9dbbff",
            "#3a4150", "#111419", "#0f1114", "#ffc35c"),
        Make("neon", "Neon", "Киберпанк · фиолет и розовый неон", false,
            "#0c0714", "#150e23", "#1c1230", "#28183f", "#f5edff", "#cbb8e8", "#8f7fb0",
            "#ff4fd8", "#22d3ee", "#1a0316", "#4ade80", "#fbbf24", "#fb7185", "#22d3ee",
            "#ff4fd8", "#22d3ee", "#1a0f33", "#ff8ae2", 0.07, 0.14, 0.14, 0.10),
        Make("paper", "Paper", "Светлая · тёплый фон и индиго", true,
            "#edeae3", "#f8f6f0", "#efebe4", "#e3ded4", "#1c1f26", "#3e4350", "#6c6d72",
            "#3d5ad6", "#2e47b8", "#ffffff", "#1e8c5a", "#a35d0c", "#c33d32", "#2467b8",
            "#7f6bff", "#e2622a", "#2a2370", "#ffcb5c", 0.10, 0.20, 0.10, 0.10),
        Make("midnight", "Midnight Pro", "Глубокий синий · платина и лёд", false,
            "#070c17", "#0f1728", "#152039", "#1d2c4d", "#e9f1ff", "#b9c7de", "#7c8da8",
            "#5bd0f5", "#3c8dff", "#04121b", "#63d6a8", "#ffb454", "#ff7a7a", "#7bb8ff",
            "#5bb6ff", "#3c55e8", "#17286a", "#ffcb5c", 0.07, 0.14, 0.12, 0.10),
        Make("ember", "Ember", "Тёмный янтарь · тёплый закат", false,
            "#0b0c10", "#14161b", "#1b1e25", "#252a33", "#f4efe7", "#cfc8bd", "#8f887c",
            "#ffb15c", "#ff8b4d", "#1e1305", "#7ed9a0", "#ffb15c", "#ff7e70", "#84c7ff",
            "#ffcb79", "#e0652a", "#2a1708", "#ffb15c"),
    };

    public static CenterThemeSpec Current { get; private set; } = All[^1];

    public static string CurrentId => Current.Id;

    public static CenterThemeSpec? Find(string? id) =>
        All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));

    // ── общие кисти: Apply пересоздаёт их замороженными (потокобезопасно) и кладёт в ресурсы ──
    public static SolidColorBrush Bg = Frozen(Colors.Transparent), Panel = Frozen(Colors.Transparent), Panel2 = Frozen(Colors.Transparent), Panel3 = Frozen(Colors.Transparent), Field = Frozen(Colors.Transparent);
    public static SolidColorBrush Ink = Frozen(Colors.Transparent), Ink2 = Frozen(Colors.Transparent), Muted = Frozen(Colors.Transparent), Dim = Frozen(Colors.Transparent);
    public static SolidColorBrush Accent = Frozen(Colors.Transparent), Accent2 = Frozen(Colors.Transparent), AccentHi = Frozen(Colors.Transparent), OnAccent = Frozen(Colors.Transparent);
    public static SolidColorBrush Good = Frozen(Colors.Transparent), Warn = Frozen(Colors.Transparent), Bad = Frozen(Colors.Transparent), Info = Frozen(Colors.Transparent);
    public static SolidColorBrush Line = Frozen(Colors.Transparent), LineStrong = Frozen(Colors.Transparent), LineHover = Frozen(Colors.Transparent);
    public static SolidColorBrush AccentSoft = Frozen(Colors.Transparent), WarnSoft = Frozen(Colors.Transparent), WarnBorder = Frozen(Colors.Transparent);
    public static SolidColorBrush ChartGrid = Frozen(Colors.Transparent), CurveFill = Frozen(Colors.Transparent);
    public static SolidColorBrush HoverBg = Frozen(Colors.Transparent), PressedBg = Frozen(Colors.Transparent), ActiveBg = Frozen(Colors.Transparent);
    public static SolidColorBrush Track = Frozen(Colors.Transparent), ScrollThumb = Frozen(Colors.Transparent), HoverFill = Frozen(Colors.Transparent), PressFill = Frozen(Colors.Transparent);
    public static SolidColorBrush ChipBg = Frozen(Colors.Transparent);
    public static SolidColorBrush MarkA = Frozen(Colors.Transparent), MarkB = Frozen(Colors.Transparent), MarkIris = Frozen(Colors.Transparent), MarkPulse = Frozen(Colors.Transparent);

    public static BrandPalette Brand => new(Current.MarkA, Current.MarkB, Colors.White, Current.MarkIris, Current.MarkIris, Current.MarkPulse);

    public static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)Math.Round(a.R + (b.R - a.R) * t),
        (byte)Math.Round(a.G + (b.G - a.G) * t),
        (byte)Math.Round(a.B + (b.B - a.B) * t));

    public static Color WithAlpha(Color c, double alpha) =>
        Color.FromArgb((byte)Math.Round(Math.Clamp(alpha, 0, 1) * 255), c.R, c.G, c.B);

    public static SolidColorBrush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    public static SolidColorBrush Soft(Color c, double alpha) => Frozen(WithAlpha(c, alpha));

    public static void Apply(string? id)
    {
        Current = Find(id) ?? Current;
        var t = Current;
        var overlay = t.Light ? Colors.Black : Colors.White;
        Bg = Frozen(t.Bg); Panel = Frozen(t.Panel); Panel2 = Frozen(t.Panel2); Panel3 = Frozen(t.Panel3); Field = Frozen(t.Panel);
        Ink = Frozen(t.Ink); Ink2 = Frozen(t.Ink2); Muted = Frozen(t.Muted); Dim = Frozen(Mix(t.Muted, t.Bg, 0.30));
        Accent = Frozen(t.Accent); Accent2 = Frozen(t.Accent2);
        AccentHi = Frozen(t.Light ? Mix(t.Accent, t.Bg, 0.22) : Mix(t.Accent, Colors.White, 0.22));
        OnAccent = Frozen(t.OnAccent);
        Good = Frozen(t.Good); Warn = Frozen(t.Warn); Bad = Frozen(t.Bad); Info = Frozen(t.Info);
        Line = Frozen(WithAlpha(t.Light ? t.Ink : Colors.White, t.LineA));
        LineStrong = Frozen(WithAlpha(t.Light ? t.Ink : Colors.White, t.LineStrongA));
        LineHover = Frozen(Mix(t.Panel2, overlay, 0.20));
        AccentSoft = Frozen(WithAlpha(t.Accent, t.AccentSoftA));
        WarnSoft = Frozen(WithAlpha(t.Warn, t.WarnSoftA));
        WarnBorder = Frozen(WithAlpha(t.Warn, t.WarnBorderA));
        ChartGrid = Frozen(WithAlpha(t.Light ? t.Ink : Colors.White, t.ChartGridA));
        CurveFill = Frozen(WithAlpha(t.Accent, t.CurveFillA));
        HoverBg = Frozen(Mix(t.Panel2, overlay, 0.04));
        PressedBg = Frozen(Mix(t.Panel2, overlay, 0.10));
        ActiveBg = Frozen(Mix(t.Bg, t.Accent, 0.14));
        Track = Frozen(Mix(t.Panel, overlay, 0.09));
        ScrollThumb = Frozen(Mix(t.Panel2, overlay, 0.14));
        HoverFill = Frozen(WithAlpha(overlay, 0.08));
        PressFill = Frozen(WithAlpha(overlay, 0.16));
        ChipBg = Frozen(t.Panel2);
        MarkA = Frozen(t.MarkA); MarkB = Frozen(t.MarkB); MarkIris = Frozen(t.MarkIris); MarkPulse = Frozen(t.MarkPulse);
        Register();
    }

    /// <summary>Кладёт кисти в ресурсы приложения для DynamicResource в XAML.</summary>
    public static void Register(ResourceDictionary? dict = null)
    {
        dict ??= Application.Current?.Resources;
        if (dict == null) return;
        dict["CC.Bg"] = Bg; dict["CC.Panel"] = Panel; dict["CC.Panel2"] = Panel2; dict["CC.Panel3"] = Panel3; dict["CC.Field"] = Field;
        dict["CC.Ink"] = Ink; dict["CC.Ink2"] = Ink2; dict["CC.Muted"] = Muted; dict["CC.Dim"] = Dim;
        dict["CC.Accent"] = Accent; dict["CC.Accent2"] = Accent2; dict["CC.AccentHi"] = AccentHi; dict["CC.OnAccent"] = OnAccent;
        dict["CC.Good"] = Good; dict["CC.Warn"] = Warn; dict["CC.Bad"] = Bad; dict["CC.Info"] = Info;
        dict["CC.Line"] = Line; dict["CC.LineStrong"] = LineStrong; dict["CC.LineHover"] = LineHover;
        dict["CC.AccentSoft"] = AccentSoft; dict["CC.WarnSoft"] = WarnSoft; dict["CC.WarnBorder"] = WarnBorder;
        dict["CC.ChartGrid"] = ChartGrid; dict["CC.CurveFill"] = CurveFill;
        dict["CC.HoverBg"] = HoverBg; dict["CC.PressedBg"] = PressedBg; dict["CC.ActiveBg"] = ActiveBg;
        dict["CC.Track"] = Track; dict["CC.ScrollThumb"] = ScrollThumb; dict["CC.HoverFill"] = HoverFill; dict["CC.PressFill"] = PressFill;
        dict["CC.ChipBg"] = ChipBg;
    }
}
