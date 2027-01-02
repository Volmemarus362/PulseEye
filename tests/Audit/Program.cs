using System.IO;
using System.Reflection;
using PulseEye;
using PulseEye.Services;
using System.Windows.Interop;

class Probe {
[STAThread] static void Main() {
var t = DateTime.UtcNow;
var root = Directory.CreateDirectory(Path.Combine(Environment.GetEnvironmentVariable("PULSEEYE_DATA_DIR")!, Guid.NewGuid().ToString("N"))).FullName;
var app = "ExampleIndie2027";
bool byPath = GameSessionDetector.IsLikelyGameName(app,@"D:\Games\ExampleIndie2027.exe");
GameSessionDetector.Cache[app]=(byPath,long.MaxValue);
var analyzer = new SessionAnalyzer(dataDirectory:root);
for(int i=0;i<=35;i++) analyzer.AddFpsSnapshot(t.AddSeconds(i),80,app);
analyzer.EndSession();
var file = Path.Combine(root, "session-reports.json");
var loaded = new SessionAnalyzer(dataDirectory:root);
Console.WriteLine($"Indie: byPath={byPath}, before={analyzer.GetReports().Count}, saved={File.ReadAllText(file).Contains(app)}, after={loaded.GetReports().Count}, error={loaded.LastError}");
for(int i=0;i<=35;i++) loaded.AddFpsSnapshot(t.AddSeconds(i),80,"cs2");
loaded.EndSession();
Console.WriteLine($"After next game, old record in file={File.ReadAllText(file).Contains(app)}");
var sa = new SessionAnalyzer();
var rec = new SnapshotRecorder(new HistoryJournal(),sa);
for(int i=0;i<4;i++) rec.Record(new SensorSnapshot {Time=t.AddSeconds(i), FpsOk=true, FpsLabel="cs2",Fps=100,GpuOk=true, GpuTemp=60,GpuThrottlePower=i==2,GpuThrottleText=i==2?"GPU_POWER":"", StutterCountDelta=i==2?1:0});
var r=sa.EndSession()!;
Console.WriteLine($"Power and stutter same sample: events={r.ThrottleEvents}, stutters={r.StutterCount}, power stutters={r.StutterPowerCount}");
var invalid = new SensorSnapshot { CpuLoadOk=false, CpuLoad=0 };
Console.WriteLine($"No CPU: history={HistorySample.FromSnapshot(invalid).CpuLoadPercent}, report={SessionEnvironmentSample.FromSnapshot(invalid).CpuLoadPercent}");
var time=t;
var alerts = new AlertService(clock:()=>time);
var cfg=new AppSettings {AlertsEnabled=true, AlertSound=false,AlertBatteryPercent=15,AlertFanZeroRpm=true};
SensorSnapshot Hid(int percent,bool charging) => new(){WirelessBatteries=new[]{new WirelessBatteryInfo{DeviceId="m1",Name="Test",Percent=percent,IsCharging=charging}}};
foreach(var (secs,pct,ch) in new[]{(0,10,false),(30,11,true),(60,11,false),(420,9,false)}) {
time=t.AddSeconds(secs); Console.WriteLine($"Battery {secs}s {pct}% charging={ch} alerts={alerts.Evaluate(Hid(pct,ch),cfg).Count}");}
var still=new SensorSnapshot {GpuOk=true,GpuTemp=75,GpuTempSensorAvailable=true,GpuLoad=60,GpuFanRpmKnown=true,GpuFanCount=1,GpuFanPercent=50,GpuFanRpm=0};
alerts.Evaluate(still,cfg); cfg.AlertsEnabled=false; time=time.AddSeconds(2); alerts.Evaluate(new(),cfg); time=time.AddMinutes(1);cfg.AlertsEnabled=true;
Console.WriteLine($"0 RPM immediately after re-enable={alerts.Evaluate(still,cfg).Any(a=>a.Key=="gpu_fan_zero_rpm")}");
var blocked=Path.Combine(root,"plainFile"); File.WriteAllText(blocked,"test");
var store = new SettingsService(new[]{blocked});
var s = store.Load();
Console.WriteLine($"Save={store.Save(s)}, stamp={s.SavedAtUtc.HasValue}, loadWarning={!store.LoadProblem.IsEmpty}, error={store.LastError!=null}");
var unwritable = new SessionAnalyzer(dataDirectory:blocked);
for(int i=0;i<=35;i++) unwritable.AddFpsSnapshot(t.AddSeconds(i),60,"cs2");
unwritable.EndSession();
Console.WriteLine($"Report write failure: visible={unwritable.GetReports().Count}, error={unwritable.LastError!=null}, after restart={new SessionAnalyzer(dataDirectory:blocked).GetReports().Count}");
using var monitor = new MonitorService();
var config = new AppSettings {WidgetDisabled=true,HotkeysEnabled=true}; config.Normalize();
var w = new MainWindow(monitor, config, ()=>{});
Console.WriteLine($"Disabled widget startup: hotkeys enabled={config.HotkeysEnabled}, handle={new WindowInteropHelper(w).Handle}, registered=[{typeof(MainWindow).GetField("_registeredHotkeys",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(w)}]");
w.Close();
var h=new HistoryJournal(TimeSpan.FromMinutes(10),TimeSpan.FromSeconds(1));
for(int i=0;i<=180;i++)h.Add(new HistorySample{ Timestamp=t.AddSeconds(2*i),CpuLoadPercent=32});
h.Resize(TimeSpan.FromMinutes(1));
Console.WriteLine($"Resize to 60s: retained={(h.GetAll()[^1].Timestamp-h.GetAll()[0].Timestamp).TotalSeconds}s, samples={h.Count}");
var server=new WebPanelServer();
using(var http=new System.Net.Http.HttpClient{Timeout=TimeSpan.FromSeconds(4)}) {
if(server.Start(19846,false)) {
server.PublishSnapshot(new SensorSnapshot {GpuName="old sample",GpuOk=true,GpuLoad=66});
server.Stop();
if(server.Start(19846,false)) {
string json=http.GetStringAsync(server.LocalUrl+"/api/snapshot").GetAwaiter().GetResult();
Console.WriteLine($"Web: before new data after restart, contains old sample={json.Contains("old sample")}");
}
}
server.Dispose();
}
var lengthy=new SessionAnalyzer();
var timer=System.Diagnostics.Stopwatch.StartNew();
var timestamp=t;
for(int i=0;i<1001000;i++){
 int ms=i<1000?100:5;
 timestamp=timestamp.AddMilliseconds(ms);
 lengthy.AddFrame(ms,timestamp,"cs2");
}
timer.Restart();
var report=lengthy.EndSession()!;
Console.WriteLine($"Long session: frames={report.Frames}, average={report.AvgFps:0.00}, worst={report.WorstFrameMs}, low1={report.Low1Fps}, low01={report.Low01Fps}, EndSession={timer.ElapsedMilliseconds}ms");
var feed="<feed xmlns='http://www.w3.org/2005/Atom'><entry><link href='https://github.com/Volmemarus362/PulseEye/releases/tag/v4.1.0-beta.1'/></entry><entry><link href='https://github.com/Volmemarus362/PulseEye/releases/tag/v4.0.7'/></entry></feed>";
var beta=UpdateService.ParseReleasesFeed(feed,new Version(4,0,7));
Console.WriteLine($"Atom beta: update available={beta.UpdateAvailable}, version={beta.LatestVersion}, file={beta.Installer?.Name}");

var trace=Enumerable.Range(0,1201).Select(i=>new HistorySample {Timestamp=t.AddSeconds(i),CpuLoadPercent=i==1198?99:i==1199?1:50}).ToList();
var graph=HistoryJournal.Downsample(trace,600,HistoryMetric.CpuLoad);
Console.WriteLine($"Graph last={graph.Last().CpuLoadPercent}, actual last={trace.Last().CpuLoadPercent}, plotted count={graph.Count}");
var a2=new SessionAnalyzer();
for(int i=0;i<2;i++){
var fresh=new SensorSnapshot{Time=t.AddSeconds(i)};
MonitorService.ApplyFps(fresh,new SensorPayload{FpsAvailable=true,Fps=100,FpsApp="cs2",FrametimeMs=10,GpuBusyMs=9},i==0,new double[48]);
a2.AddFpsSnapshot(fresh.Time,fresh.Fps,fresh.FpsLabel);a2.AddSnapshot(fresh);
}
var lastS=new SensorSnapshot{Time=t.AddSeconds(2)};
MonitorService.ApplyFps(lastS,new SensorPayload{FpsAvailable=true,Fps=100,FpsApp="cs2",FrametimeMs=10,GpuBusyMs=9},false,new double[48]);
a2.AddFpsSnapshot(lastS.Time,lastS.Fps,lastS.FpsLabel);a2.AddSnapshot(lastS);
Console.WriteLine($"One GPU Busy sample reused three times: verdict={a2.EndSession()?.BottleneckVerdict}");
ThemeTests.Run(); Environment.ExitCode=T.Summary();

var secondary = Path.Combine(root,"backup");
var primary = Path.Combine(root,"primary");
Directory.CreateDirectory(secondary);
File.Copy(file,Path.Combine(secondary,"session-reports.json"));
var fallbackStore = new SettingsService(new[]{primary,secondary});
new SettingsService(new[]{secondary}).Save(new AppSettings{Language="ja"});
var config2=fallbackStore.Load();fallbackStore.TryUsePrimary(config2);fallbackStore.MigrateLegacyFiles();
Console.WriteLine($"Storage migration: source count={new SessionAnalyzer(dataDirectory:secondary).GetReports().Count}, primary selected={primary==fallbackStore.DirectoryPath}, target count={new SessionAnalyzer(dataDirectory:fallbackStore.DirectoryPath).GetReports().Count}");
var bar=new System.Drawing.Rectangle(0,720,1024,48);
var tray=new System.Drawing.Rectangle(800,720,224,48);
var desktop=new System.Drawing.Rectangle(0,0,1024,768);
var stripCfg=new AppSettings {TaskbarStripStyle="curve",TaskbarStripMetrics=TaskbarStripCatalog.All.ToList()};
stripCfg.Normalize();
var visual=new System.Windows.Media.DrawingVisual();
int width;
using(var dc=visual.RenderOpen()){
width=(int)Math.Ceiling(PulseEye.Themes.TaskbarStripView.Render(new PulseEye.Themes.Painter(dc,1),24,new SensorSnapshot{ CpuLoad=78,GpuOk=true,GpuLoad=99,GpuTemp=75,CpuTempC=67,RamLoadPercent=45,NetOk=true,NetDownMbps=80,NetUpMbps=10,PingOk=true,PingMs=34,FpsOk=true,Fps=140 },stripCfg));
}
var spot=PulseEye.Controls.TaskbarStripWindow.Place(bar,tray,new[]{desktop},1,new System.Drawing.Size(width,24),640);
Console.WriteLine($"Strip width={width}, available=140, bounds={spot}, collision={spot?.IntersectsWith(tray)}");
var pwr = new FakeGpu();
var supervisor = new GpuFanSupervisor(pwr,()=>false,_=>default);
var profileCfg = new AppSettings{GameProfilesEnabled=true,GameProfiles=new(){new GameProfileConfig{MatchProcess="cs2",GpuPowerLimitPercent=80}}};
profileCfg.Normalize();
var journal=new PowerPlanJournal(root);
using var profiles=new GameProfileService(new FakePlan(),journal:journal);
var active=new SensorSnapshot {FpsOk=true,Fps=130,FpsLabel="cs2",GpuPowerDefaultW=200,GpuPowerLimitW=280,GpuOk=true,GpuDeviceId="demo",GpuPowerMinW=60,GpuPowerMaxW=300};
var enter=profiles.Evaluate(active,profileCfg);
var exit=profiles.ForceRestore(profileCfg);
Console.WriteLine($"Power: initial=280W, enter={enter?.SetGpuPowerLimitPercent}%, restore={exit?.SetGpuPowerLimitPercent}%, stock={exit?.RestoreStockPowerLimit}, journal empty={journal.GpuPowerLimit==null}");
var pair=new SessionReport {AppName="cs2",AvgFps=100,StutterCount=1,DurationSeconds=60};
var other=new SessionReport {AppName="cs2",AvgFps=100,StutterCount=10,DurationSeconds=3600};
Console.WriteLine($"Stutter rate 1/min -> 0.167/min: {SessionComparer.CompareParts(pair,other).Last()}");
}
}


class FakeGpu : IGpuFanDevice {
 public double Watts;
 public FanCommandResult SetPowerLimitWatts(double watts) {Watts=watts;return new(true,LocText.Empty,null);}
 public FanCommandResult ResetPowerLimitDefault()=>throw new NotImplementedException();
 public FanCommandResult SetFanAuto()=>throw new NotImplementedException();
 public FanCommandResult SetFanManual(int percent)=>throw new NotImplementedException();
 public bool? IsFanAuto()=>null;
 public void Dispose(){}
}
class FakePlan: IPowerPlanSwitcher{
 public Guid? GetActiveScheme()=>null;
 public bool SetActiveScheme(Guid g)=>throw new NotImplementedException();
}



