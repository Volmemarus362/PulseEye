using PulseEye.Themes;
using System.IO;
using PulseEye;
using PulseEye.Services;

class Edge {
[STAThread] static void Main(){
string root = Directory.CreateDirectory(Path.Combine(Environment.GetEnvironmentVariable("PULSEEYE_DATA_DIR")!,Guid.NewGuid().ToString("N"))).FullName;
string Dir(string sub)=>Directory.CreateDirectory(Path.Combine(root,sub)).FullName;
string Reports(string dir)=>Path.Combine(dir,"session-reports.json");
string A=Dir("a"), B=Dir("b");
var t=DateTime.UtcNow;
void Play(string dir,int fps){
 var sa=new SessionAnalyzer(dataDirectory:dir);
 for(int i=0;i<=35;i++) sa.AddFpsSnapshot(t.AddSeconds(i),fps,"cs2");
 sa.EndSession();
}
SettingsService Open()=>new SettingsService(new[]{A,B});
var prefs=new AppSettings{ProfileId=Guid.NewGuid()};
new SettingsService(new[]{B}).Save(prefs); Play(B,90);
Thread.Sleep(40);
new SettingsService(new[]{A}).Save(prefs);
File.WriteAllText(Reports(A),"{\"version\":2,\"reports\":[]}");
var s=Open(); var cfg=s.Load(); var ok=s.TryUsePrimary(cfg);s.MigrateLegacyFiles();
int Visible(SettingsService x)=>new SessionAnalyzer(dataDirectory:x.SelectedReportDirectory??x.DirectoryPath).GetReports().Count;
Console.WriteLine($"02a same profile, primary settings newer: ok={ok}, conflict={s.ReportConflict!=null}, visible={Visible(s)}, backupCount={new SessionAnalyzer(dataDirectory:B).GetReports().Count}");
Play(A,60);Thread.Sleep(40);new SettingsService(new[]{B}).Save(prefs);
s=Open();cfg=s.Load();s.TryUsePrimary(cfg);bool asked=s.ReportConflict!=null;
s.SelectReports(true);bool chose=s.SelectedReportDirectory==A;bool saved=s.Save(cfg);
s=Open();cfg=s.Load();s.TryUsePrimary(cfg);
Console.WriteLine($"02b asked={asked}, chosenPrimary={chose}, saved={saved}, askedAgain={s.ReportConflict!=null}, primaryBackup={File.Exists(Reports(A)+".conflict.bak")}, fallbackBackup={File.Exists(Reports(B)+".conflict.bak")}");
var C=Dir("c");Play(C,80);
var c=Reports(C);File.WriteAllText(c,System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(c),"\"version\"\\s*:\\s*2","\"version\":1"));
Directory.CreateDirectory(c+".v1.bak");
var legacy=new SessionAnalyzer(dataDirectory:C);
Console.WriteLine($"01 old reports, cannot create backup: visible={legacy.GetReports().Count}, error={legacy.LastError!=null}, originalIntact={File.Exists(c)}");
var D=Dir("d");var journal=new PowerPlanJournal(D);journal.SaveLimit(new PowerOrigin(90,180123,"A"));
SensorSnapshot Gpu(double w)=>new SensorSnapshot{GpuOk=true,GpuDeviceId="A",GpuPowerDefaultW=200,GpuPowerLimitW=w,GpuPowerMinW=60,GpuPowerMaxW=300};
using(var recovery=new GameProfileService(new FakePlan(),clock:()=>t,journal:journal)){
 var act=recovery.Evaluate(Gpu(160),prefs);int retries=0;
 for(int i=0;i<120;i++){t=t.AddSeconds(1);if(recovery.Evaluate(Gpu(160),prefs)?.Origin!=null) retries++;}
 var exit=recovery.ForceRestore(prefs);
 Console.WriteLine($"04 simulated unapplied recovery: firstTarget={act?.Origin?.Milliwatts}, retries120s={retries}, retryOnExit={exit?.Origin!=null}, journalKept={journal.ReadLimit()!=null}");
}
using(var recovery=new GameProfileService(new FakePlan(),journal:journal)){
 var act=recovery.Evaluate(Gpu(200),prefs);
 Console.WriteLine($"04 restart at stock: issuedTarget={act?.Origin?.Milliwatts}");
}
var E=Path.Combine(root,"e");File.WriteAllText(E,"blocked");
var errors=new SessionAnalyzer(dataDirectory:E);
for(int i=0;i<=35;i++) errors.AddFpsSnapshot(t.AddSeconds(i),90,"cs2");
errors.EndSession();bool failed=errors.LastError!=null; File.Move(E,E+".previous");Directory.CreateDirectory(E);
Console.WriteLine($"03 retry: errorBefore={failed}, retry={errors.RetrySave()}, errorAfter={errors.LastError!=null}, onDisk={new SessionAnalyzer(dataDirectory:E).GetReports().Count}");
foreach (int ms in new[]{250,500,1000,2000}){
 var a=new SessionAnalyzer(idleGap:TimeSpan.FromSeconds(15),throttleSampleSeconds:ms/1000.0);
 var rec=new SnapshotRecorder(new HistoryJournal(),a);
 for(int dt=0;dt<=32000;dt+=ms){
  bool limited=dt>8000 && dt<=12000;
  var snap=new SensorSnapshot{Time=t.AddMilliseconds(dt),GpuOk=true,GpuThrottlePower=limited,GpuThrottleText=limited?"GPU_POWER":""};
  MonitorService.ApplyFps(snap,new SensorPayload{FpsAvailable=true,Fps=100,FpsApp="cs2",FrametimeMs=10,GpuBusyMs=9,StutterCountDelta=dt==10000?1:0},dt%2000==0,new double[48]);
  rec.Record(snap);
 }
 var r=a.EndSession()!;
 Console.WriteLine($"07-08 ms={ms} stutters={r.StutterCount} power={r.StutterPowerCount} events={r.ThrottleEvents} seconds={r.ThrottleSeconds} verdict={r.BottleneckVerdict}");
}
string F=Dir("f");
var queue=new SettingsService(new[]{F});var p0=queue.Load();
var tasks=new List<Task<bool>>();
for(int i=1;i<=20;i++){p0.HistoryMinutes=i; tasks.Add(queue.QueueSave(p0.Clone()));}
p0.HistoryMinutes=42;bool final=queue.Save(p0);
Console.WriteLine($"03 queue: writes={tasks.Count(task=>task.IsCompletedSuccessfully&&task.Result)}, shutdown={final}, minutes={new SettingsService(new[]{F}).Load().HistoryMinutes}");
Console.WriteLine($"05 existing install scope={UpdateService.InstallScope(@"C:\Program Files\PulseEye")??"unknown"}, portable={UpdateService.InstallScope()??"unknown"}, portable default target={UpdateService.InstallDestination}");
var config=new AppSettings();config.Normalize();config.SetEnabled(MetricKind.CpuCores,true);
var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static;
var build=typeof(StudioDense).GetMethod("Build",flags)!;
var rows=(List<DenseItem>)build.Invoke(null,new object[]{new SensorSnapshot{CpuLoadOk=false,CpuCores=Array.Empty<double>()},config,new StudioLook()})!;
var mem=typeof(StudioCardTheme).GetMethod("MemoryText",flags)!.Invoke(null,new object[]{0d,0d});
Console.WriteLine($"11 absent readings: cores={rows.First(r=>r.Visual==DenseVisual.Cores).Value}, RAM detail={mem}");
var bar=new System.Drawing.Rectangle(0,720,1024,48);
var tray=new System.Drawing.Rectangle(800,720,224,48);
var desktops=new[]{new System.Drawing.Rectangle(0,0,1024,768)};
foreach(int right in new[]{0,640}){
 var spot=PulseEye.Controls.TaskbarStripWindow.PlaceOnBar(bar,tray,desktops,1,new System.Drawing.Size(312,24),right);
 Console.WriteLine($"13 reportedRight={right} realRight=640 left={spot?.Left} overlapsApps={spot?.Left<640} placed={spot.HasValue}");
}
var fits=PulseEye.Controls.TaskbarStripWindow.Place(bar,tray,desktops,1,new System.Drawing.Size(120,24),640);
Console.WriteLine($"13 measured band, strip 120: left={fits?.Left} overlapsApps={fits?.Left<640} placed={fits.HasValue}");
Console.WriteLine($"13 live {PulseEye.Controls.TaskbarStripWindow.MeasureSummary()}");
var indie="IndieExample2027";GameSessionDetector.Cache[indie]=(true,long.MaxValue);
var G=Dir("g");var first=new SessionAnalyzer(dataDirectory:G);
for(int i=0;i<=35;i++)first.AddFpsSnapshot(t.AddSeconds(i),90,indie);
first.EndSession();GameSessionDetector.ClearCache();Play(G,60);GameSessionDetector.ClearCache();
var second=new SessionAnalyzer(dataDirectory:G);
Console.WriteLine($"01 indie after two reloads, cache cleared, next session: indieVisible={second.GetReports().Any(x=>x.AppName==indie)}, count={second.GetReports().Count}");
var cfgStrip=new AppSettings{TaskbarStripStyle="curve",TaskbarStripMetrics=TaskbarStripCatalog.All.ToList()};cfgStrip.Normalize();
var vis=new System.Windows.Media.DrawingVisual();
foreach(double scale in new[]{1,1.25,1.5,2}){
 double Draw(double px){using var dc=vis.RenderOpen();return Math.Ceiling(scale*PulseEye.Themes.TaskbarStripView.Render(new PulseEye.Themes.Painter(dc,scale),24,Gpu(160),cfgStrip,Math.Floor(px/scale)));}
 Console.WriteLine($"13 scale={scale} initial={Draw(1200)}, at140={Draw(140)}, back={Draw(1200)}");
}
}}
class FakePlan: IPowerPlanSwitcher{
 public Guid? GetActiveScheme()=>null;
 public bool SetActiveScheme(Guid g)=>throw new NotImplementedException();
}
