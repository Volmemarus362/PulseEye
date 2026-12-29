using System.Text.Json;
using System.Text.RegularExpressions;
using PulseEye;
using PulseEye.Services;

/// <summary>Регрессионные проверки находок UI/UX-ревью 4.0.4 (версия 4.0.5).</summary>
internal static class Review405Tests
{
    public static void Run()
    {
        T.Run(FanStatus);
        T.Run(FanAutoState);
        T.Run(SessionCompare);
        T.Run(SnapshotHonesty);
        T.Run(WebPanelHtml);
    }

    private sealed class FakeFan : IGpuFanDevice
    {
        public bool AutoFails;
        public FanCommandResult SetFanManual(int percent) => new(true, LocText.Empty, null);
        public FanCommandResult SetFanAuto() =>
            AutoFails ? new FanCommandResult(false, "нет данных", null) : new FanCommandResult(true, LocText.Empty, null);
        public FanCommandResult SetPowerLimitWatts(double watts) => new(true, LocText.Empty, null);
        public FanCommandResult ResetPowerLimitDefault() => new(true, LocText.Empty, null);
        public bool? IsFanAuto() => null;
        public void Dispose() { }
    }

    private static void FanStatus()
    {
        Loc.SetLanguage("ru");
        string known = ControlCenterWindow.FanSpeedText(58, 1740, true);
        T.Check(known.Contains("58%") && known.Contains("1740") && !known.Contains("недоступен"), "review: fan speed shows percent and rpm");
        string unknown = ControlCenterWindow.FanSpeedText(58, 0, false);
        T.Check(unknown.Contains("58%") && unknown.Contains("—") && unknown.Contains("Датчик оборотов недоступен"),
            "review: unknown fan rpm is an explicit dash with explanation");
        string mainKnown = ControlCenterWindow.FanSpeedMainText(58, 1740, true);
        T.Check(mainKnown == "58% · 1740 об/мин" && !mainKnown.Contains('\n'),
            "review: fan main value is a single line with confirmed rpm");
        T.Check(ControlCenterWindow.FanSpeedMainText(58, 0, true) == "58% · 0 об/мин",
            "review: confirmed zero rpm stays a real value in the main line");
        string mainUnknown = ControlCenterWindow.FanSpeedMainText(58, 0, false);
        T.Check(mainUnknown == "58% · —" && !mainUnknown.Contains('\n'),
            "review: unknown rpm main value is a single-line dash");

        T.Check(ControlCenterWindow.FanStatusView("auto", "Прошивка", GpuFanAutoState.Confirmed, false).Tone == PulseEye.FanStatusTone.Good,
            "review: confirmed Auto is green");
        var unconfirmed = ControlCenterWindow.FanStatusView("auto", "Прошивка", GpuFanAutoState.Unconfirmed, false);
        T.Check(unconfirmed.Tone == PulseEye.FanStatusTone.Warning && unconfirmed.Text.Contains("не подтверждён"),
            "review: unconfirmed return to Auto is a warning, not green");
        T.Check(ControlCenterWindow.FanStatusView("auto", "Прошивка", GpuFanAutoState.Unknown, false).Tone == PulseEye.FanStatusTone.Info,
            "review: unknown Auto state is neutral");
        T.Check(ControlCenterWindow.FanStatusView("manual", "Вручную", GpuFanAutoState.Unknown, false).Tone == PulseEye.FanStatusTone.Info,
            "review: manual mode is neutral");
        T.Check(ControlCenterWindow.FanStatusView("auto", "Прошивка", GpuFanAutoState.Confirmed, true).Text.Contains("профилем игры"),
            "review: a profile override is explained in the status");
    }

    private static void FanAutoState()
    {
        var now = new DateTime(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);
        var cool = new GpuFanInputs(true, 50, 60, 55);
        var fan = new FakeFan();
        var sv = new GpuFanSupervisor(fan, () => false, _ => default, () => now);
        T.Check(sv.AutoState == GpuFanAutoState.Unknown, "review: Auto is not confirmed before any firmware reply");
        T.Check(sv.SetPolicy(new GpuFanPolicy("manual", 50), cool).Ok && sv.AutoState == GpuFanAutoState.Unknown,
            "review: manual mode does not confirm Auto");
        T.Check(sv.SetPolicy(GpuFanPolicy.Auto, cool).Ok && sv.Mode == "auto" && sv.AutoState == GpuFanAutoState.Confirmed,
            "review: confirmed firmware return makes Auto green");

        sv.SetPolicy(new GpuFanPolicy("manual", 60), cool);
        fan.AutoFails = true;
        sv.Step(cool with { GpuTempC = 90 });
        T.Check(sv.Mode == "auto" && sv.AutoState == GpuFanAutoState.Unconfirmed,
            "review: a failed return to Auto is not shown as confirmed");
        now = now.AddSeconds(5);
        fan.AutoFails = false;
        sv.Step(cool);
        T.Check(sv.Mode == "auto" && sv.AutoState == GpuFanAutoState.Confirmed,
            "review: a retried return confirms Auto");
        sv.SetPolicy(new GpuFanPolicy("manual", 45), cool);
        sv.Close();
    }

    private static SessionReport Report(string app, double avg, double low1, double worstMs, double gpu, double cpu, int stutter) => new()
    {
        Id = Guid.NewGuid().ToString("N"),
        AppName = app,
        StartUtc = new DateTime(2026, 12, 29, 10, 0, 0, DateTimeKind.Utc),
        EndUtc = new DateTime(2026, 12, 29, 10, 30, 0, DateTimeKind.Utc),
        DurationSeconds = 1800,
        AvgFps = avg,
        Low1Fps = low1,
        WorstFrameMs = worstMs,
        GpuTempMaxC = gpu,
        CpuTempMaxC = cpu,
        StutterCount = stutter,
    };

    private static void SessionCompare()
    {
        Loc.SetLanguage("ru");
        var aOld = Report("GameA", 100, 80, 12, 70, 65, 2);
        var aNew = Report(" gamea ", 120, 90, 9, 65, 62, 1);
        var aMid = Report("GameA", 110, 85, 10, 68, 63, 1);
        var b = Report("GameB", 60, 50, 20, 70, 65, 5);

        T.Check(SessionComparer.SameApp(aOld, aNew), "review: same game names match ignoring case and spaces");
        T.Check(!SessionComparer.SameApp(aOld, b), "review: different games are not compared");
        var pair = SessionComparer.DefaultPair(new[] { aNew, b, aMid, aOld });
        T.Check(ReferenceEquals(pair.Candidate, aNew) && ReferenceEquals(pair.Baseline, aMid),
            "review: default pair is the newest game with its previous report");
        var none = SessionComparer.DefaultPair(new[] { aOld, b });
        T.Check(none.Baseline == null && none.Candidate == null, "review: no pair when every game has one report");

        var mixed = SessionComparer.CompareParts(aOld, b);
        T.Check(mixed.Count == 1 && mixed[0].Tone == SessionVerdictTone.Neutral && mixed[0].Text.Contains("Разные игры"),
            "review: different games give a neutral note, not numeric deltas");

        var parts = SessionComparer.CompareParts(aOld, aNew);
        T.Check(parts.Any(p => p.Tone == SessionVerdictTone.Better && p.Text.Contains("средний FPS")),
            "review: more average FPS is a better part");
        T.Check(parts.Any(p => p.Tone == SessionVerdictTone.Better && p.Text.Contains("макс. температура GPU")),
            "review: lower GPU temperature is a better part");
        T.Check(parts.Any(p => p.Tone == SessionVerdictTone.Better && p.Text.Contains("1% low")),
            "review: a higher 1% low is a better part");
        T.Check(parts.Any(p => p.Tone == SessionVerdictTone.Better && p.Text.Contains("худший кадр")),
            "review: a smaller worst frame time is better");
        T.Check(parts.Any(p => p.Tone == SessionVerdictTone.Better && p.Text.Contains("статтеры")),
            "review: fewer stutters is a better part");
        var same = SessionComparer.CompareParts(aOld, Report("GameA", 100.2, 80.1, 12.1, 70.2, 65.1, 2));
        T.Check(same.Count == 1 && same[0].Tone == SessionVerdictTone.Neutral && same[0].Text.Contains("практически одинаковы"),
            "review: differences within tolerance read as practically identical");
    }

    private static void SnapshotHonesty()
    {
        var s = new SensorSnapshot
        {
            Time = DateTime.Now,
            GpuOk = true, GpuTemp = 55, GpuTempSensorAvailable = false,
            GpuMemTotalMb = 0, GpuPowerW = 0, GpuHotspotC = null,
            GpuFanRpmKnown = false, GpuClockGraphicsMhz = 0,
            CpuLoad = 0, CpuLoadOk = false, CpuTempC = null,
            RamTotalGb = 32, RamLoadPercent = 40, RamUsedGb = 12.8,
            FpsOk = false, NetOk = false,
        };
        using var json = JsonDocument.Parse(WebPanelServer.SerializeSnapshot(s));
        var root = json.RootElement;
        var gpu = root.GetProperty("gpu");
        T.Check(gpu.GetProperty("tempOk").GetBoolean() == false, "review: unavailable GPU temperature has tempOk=false");
        T.Check(gpu.GetProperty("memOk").GetBoolean() == false, "review: unavailable VRAM total has memOk=false");
        T.Check(gpu.GetProperty("powerOk").GetBoolean() == false, "review: unavailable GPU power has powerOk=false");
        T.Check(gpu.GetProperty("hotspotOk").GetBoolean() == false, "review: missing hotspot has hotspotOk=false");
        T.Check(gpu.GetProperty("fanRpmOk").GetBoolean() == false, "review: unknown fan rpm has fanRpmOk=false");
        var cpu = root.GetProperty("cpu");
        T.Check(cpu.GetProperty("loadOk").GetBoolean() == false && cpu.GetProperty("ok").GetBoolean() == false,
            "review: failed CPU counter is not reported as a real 0%");
        T.Check(cpu.GetProperty("tempOk").GetBoolean() == false, "review: missing CPU temperature has tempOk=false");
        T.Check(root.GetProperty("ram").GetProperty("ok").GetBoolean(), "review: measured RAM stays ok");
        T.Check(root.GetProperty("fps").GetProperty("ok").GetBoolean() == false, "review: absent FPS stays not ok");
    }

    private static void WebPanelHtml()
    {
        string panel = WebPanelServer.BuildPanelHtml("horizon");
        T.Check(panel.Contains("function setOffline(){") && panel.Contains("offlineTimer=setTimeout(setOffline,8000)"),
            "review: phone panel marks data stale on close and on a silence timer");
        T.Check(panel.Contains("ws.onclose=()=>{setOffline();setTimeout(connect,1500)}") && panel.Contains("ws.onerror=()=>setOffline()"),
            "review: phone panel marks data stale on ws close and error");
        T.Check(panel.Contains("d.gpu.tempOk!==false") && panel.Contains("const cpuLoadOk=d.cpu.loadOk!==false"),
            "review: phone panel respects ok flags instead of showing zeros");
        string obs = WebPanelServer.BuildObsHtml("horizon", "wide");
        T.Check(obs.Contains("@media (max-width:520px)"), "review: OBS strip has a narrow-width layout");
        T.Check(obs.Contains("gpu.tempOk!==false") && obs.Contains("d.cpu.loadOk!==false"),
            "review: OBS strip respects ok flags");
        T.Check(obs.Contains("ws.onclose=()=>{setOffline();setTimeout(connect,1500)}") && obs.Contains("setTimeout(setOffline,8000)"),
            "review: OBS strip marks data stale when the feed stops");
        T.Check(panel.Contains("noCores") && !panel.Contains("undefined++"),
            "review: empty core list has an explanatory label");
        foreach (var (name, html) in new[] { ("panel", panel), ("obs", obs) })
        {
            var ids = Regex.Matches(html, "id=\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value).ToHashSet();
            var used = Regex.Matches(html, "getElementById\\('([^']+)'\\)").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
            var missing = used.Where(id => !ids.Contains(id)).ToList();
            T.Check(used.Count > 0 && missing.Count == 0, $"review: every JS element id exists in {name} HTML [{string.Join(", ", missing)}]");
        }
    }
}
