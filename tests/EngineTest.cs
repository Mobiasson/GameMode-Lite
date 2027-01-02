using System; using System.Diagnostics; using System.Drawing; using System.IO; using System.Linq; using System.Threading; using System.Windows.Forms;
using GameModeLite;
static class T { [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();
  static int Count(string n){ return Process.GetProcessesByName(n).Length; }
  static bool Until(Func<bool> f,int s){ var w=Stopwatch.StartNew(); while(w.Elapsed.TotalSeconds<s){ if(f()) return true; Thread.Sleep(100);} return f(); }
  static void Ok(string what,bool b){ Console.WriteLine((b?"PASS ":"FAIL ")+what); }
  [STAThread] static void Main(string[] a){
    SetProcessDPIAware(); string d=a[0], data=Path.Combine(d,"data"); Directory.CreateDirectory(data);
    foreach(var f in Directory.GetFiles(data)) File.Delete(f);
    string argfile=Path.Combine(data,"args.out");
    Func<string,string,Process> run=(n,x)=>Process.Start(new ProcessStartInfo(Path.Combine(d,n+".exe"),x){UseShellExecute=false});
    var c=new Config{DetectSteam=false,CloseRiot=true,CloseHelper=true,PollSeconds=1,ReopenDelay=4}; c.Games.Add("GmlFakeGame");
    c.Apps.Add(new AppRule{Name="GmlFakeApp",Force=true}); c.Apps.Add(new AppRule{Name="GmlFakeSoft",Force=false});
    c.Apps.Add(new AppRule{Name="GmlFakeNo",Force=true,Reopen=false}); c.Apps.Add(new AppRule{Name="explorer",Force=true});
    string ini=Path.Combine(data,"s.ini"); c.Save(ini); c=Config.Load(ini);
    Ok("settings round trip",c.Apps.Count==4&&c.Apps[0].Force&&c.Apps[0].Reopen&&!c.Apps[1].Force&&!c.Apps[2].Reopen&&c.ReopenDelay==4&&!c.DetectSteam&&c.CloseRiot&&c.CloseHelper); c.CloseRiot=c.CloseHelper=false; // the real Riot Client and helper must never be touched by a test
    int ex=Count("explorer");
    run("GmlFakeApp","\""+argfile+"\" \"two words\""); run("GmlFakeSoft",""); run("GmlFakeNo","");
    var e=new Engine(data){Cfg=c}; e.Start(); Thread.Sleep(2500);
    Ok("nothing closed without a game",Count("GmlFakeApp")==1&&Count("GmlFakeNo")==1);
    File.Delete(argfile);
    var g=run("GmlFakeGame","");
    Ok("forced app closed",Until(()=>Count("GmlFakeApp")==0,10)); Ok("no-reopen app closed",Until(()=>Count("GmlFakeNo")==0,10));
    Thread.Sleep(1500);
    Ok("app without Force left running",Count("GmlFakeSoft")==1); Ok("protected explorer untouched",Count("explorer")==ex&&ex>0); Ok("game untouched",!g.HasExited);
    Ok("pending saved",File.Exists(Path.Combine(data,"pending.txt")));
    g.Kill(); Thread.Sleep(2000); g=run("GmlFakeGame",""); Thread.Sleep(4000);
    Ok("short gap between matches does not reopen",Count("GmlFakeApp")==0);
    g.Kill(); Ok("reopened after game",Until(()=>Count("GmlFakeApp")==1,12)); Thread.Sleep(1000);
    Ok("arguments preserved",File.Exists(argfile)&&File.ReadAllText(argfile)==argfile+"|two words"); Ok("no-reopen stays closed",Count("GmlFakeNo")==0);
    e.CloseNow(); Ok("manual close",Until(()=>Count("GmlFakeApp")==0,10)); e.ReopenNow(); Ok("manual reopen",Until(()=>Count("GmlFakeApp")==1,10));
    g=run("GmlFakeGame",""); Until(()=>Count("GmlFakeApp")==0,10); Thread.Sleep(1000);
    // Another game before the apps have been reopened: what was opened in between is closed again.
    c.Games.Add("GmlFakeNo"); g.Kill(); Thread.Sleep(1800); run("GmlFakeApp",""); Thread.Sleep(300); var g2=run("GmlFakeNo","");
    Ok("closed again when another game starts",Until(()=>Count("GmlFakeApp")==0,10)); g2.Kill(); g2.WaitForExit(); g=run("GmlFakeNo","");
    Thread.Sleep(2500); run("GmlFakeApp",""); Thread.Sleep(2500); Ok("app opened by hand during a game left alone",Count("GmlFakeApp")==1);
    foreach(var p in Process.GetProcessesByName("GmlFakeApp")) {p.Kill();p.WaitForExit();}
    e.Stop(); Ok("exit restores apps",Until(()=>Count("GmlFakeApp")==1,5)); g.Kill();
    // crash recovery: pending file left behind
    foreach(var p in Process.GetProcessesByName("GmlFakeApp")) {p.Kill();p.WaitForExit();}
    File.WriteAllText(Path.Combine(data,"pending.txt"),new Launch{Name="GmlFakeApp",Exe=Path.Combine(d,"GmlFakeApp.exe")}.Serialize());
    e=new Engine(data){Cfg=c}; e.Start(); Ok("recovers after crash",Until(()=>Count("GmlFakeApp")==1,10)); e.Stop();
    foreach(var n in new[]{"GmlFakeApp","GmlFakeSoft","GmlFakeNo","GmlFakeGame"}) foreach(var p in Process.GetProcessesByName(n)) p.Kill();
    foreach(var n in new[]{"keeperpasswordmanager","RadeonSoftware","PhoneExperienceHost","NVIDIA Overlay"}) foreach(var p in Process.GetProcessesByName(n).Take(1)) Console.WriteLine("identity "+n+" = '"+Native.GetAumid(p.Id)+"'");
    Application.EnableVisualStyles();
    var s=new SettingsForm(Config.Defaults()){Quiet=true,StartPosition=FormStartPosition.Manual,Location=new Point(-9000,-9000),ShowInTaskbar=false};
    s.Show(); Application.DoEvents(); using(var b=new Bitmap(s.Width,s.Height)){ s.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height)); b.Save(Path.Combine(d,"ui.png")); }
    Ok("settings window builds",s.Build().Apps.Count==2); s.Close();
    Console.WriteLine("--- log"); Console.WriteLine(File.ReadAllText(Path.Combine(data,"log.txt")));
  }
}

