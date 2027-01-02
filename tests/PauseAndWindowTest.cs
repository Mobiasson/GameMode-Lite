using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Threading; using GameModeLite;
static class T2 {
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct SI{ public int cb; public string r,desk,title; public int a,b,c,d,e,f,g,h; public short i,j; public IntPtr k,l,m,n; }
  [StructLayout(LayoutKind.Sequential)] struct PI{ public IntPtr p,t; public int pid,tid; }
  delegate bool EW(IntPtr h,IntPtr l);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateDesktop(string n,IntPtr a,IntPtr b,int f,uint acc,IntPtr s);
  [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr d);
  [DllImport("user32.dll")] static extern bool EnumDesktopWindows(IntPtr d,EW f,IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr d,EW f,IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
  [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int m,IntPtr a,IntPtr b);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcess(string a,StringBuilder c,IntPtr p,IntPtr t,bool i,int f,IntPtr e,string d,ref SI s,out PI o);
  static bool Until(Func<bool> f,int s){ var w=Stopwatch.StartNew(); while(w.Elapsed.TotalSeconds<s){ if(f()) return true; Thread.Sleep(100);} return f(); }
  static void Ok(string w,bool b){ Console.WriteLine((b?"PASS ":"FAIL ")+w); }
  static int Count(string n){ return Process.GetProcessesByName(n).Length; }
  static string Text(IntPtr h){ var s=new StringBuilder(99); GetWindowText(h,s,99); return s.ToString(); }
  static IntPtr desk;
  static IntPtr Win(int pid){ IntPtr r=IntPtr.Zero; EnumDesktopWindows(desk,(h,l)=>{int q; GetWindowThreadProcessId(h,out q); if(q==pid&&IsWindowVisible(h)&&Text(h)=="GameMode Lite") r=h; return true;},IntPtr.Zero); return r; }
  static Process Go(string exe,string dir){ var si=new SI{desk="GmlTestDesk"}; si.cb=Marshal.SizeOf(si); PI pi; if(!CreateProcess(null,new StringBuilder("\""+exe+"\" --dir \""+dir+"\""),IntPtr.Zero,IntPtr.Zero,false,0,IntPtr.Zero,dir,ref si,out pi)) throw new Exception("cp "+Marshal.GetLastWin32Error()); return Process.GetProcessById(pi.pid); }
  // Dummy names replace every real Riot name, so the real Riot Client is never touched.
  static void Riot(string d){ string data=Path.Combine(d,"data3"); Directory.CreateDirectory(data); foreach(var f in Directory.GetFiles(data)) File.Delete(f);
    var all=new[]{"Gm3Tft","Gm3League","Gm3Client"}; foreach(var n in all) File.Copy(Path.Combine(d,"GmlFakeApp.exe"),Path.Combine(d,n+".exe"),true);
    Func<string,Process> run=n=>Process.Start(new ProcessStartInfo(Path.Combine(d,n+".exe")){UseShellExecute=false});
    var c=new Config{DetectSteam=false,PollSeconds=1,CloseRiot=true,AfterTftDelay=4,TftNames=new[]{"Gm3Tft"},OtherRiotGames=new[]{"Gm3League"},RiotClientNames=new[]{"Gm3Client"}};
    var e=new Engine(data){Cfg=c}; try{ run("Gm3Client"); e.Start(); Thread.Sleep(6000); Ok("Riot Client left alone before TFT",Count("Gm3Client")==1);
      var g=run("Gm3Tft"); Thread.Sleep(6000); Ok("Riot Client left alone during TFT",Count("Gm3Client")==1);
      g.Kill(); Thread.Sleep(1500); g=run("Gm3Tft"); Thread.Sleep(6000); Ok("quick TFT restart keeps Riot Client",Count("Gm3Client")==1);
      var l=run("Gm3League"); g.Kill(); Thread.Sleep(7000); Ok("other Riot game keeps Riot Client",Count("Gm3Client")==1&&!l.HasExited);
      l.Kill(); Ok("Riot Client closed after TFT",Until(()=>Count("Gm3Client")==0,12));
      run("Gm3Client"); Thread.Sleep(6000); Ok("reopened Riot Client is not closed again",Count("Gm3Client")==1);
      c.CloseRiot=false; g=run("Gm3Tft"); Thread.Sleep(2500); g.Kill(); Thread.Sleep(7000); Ok("setting off closes nothing",Count("Gm3Client")==1);
      c.CloseRiot=true; e.Paused=true; g=run("Gm3Tft"); Thread.Sleep(2500); g.Kill(); Thread.Sleep(7000); Ok("paused closes nothing",Count("Gm3Client")==1);
    } finally{ e.Stop(); foreach(var n in all) foreach(var p in Process.GetProcessesByName(n)) p.Kill(); } }
  // A dummy helper on its own port, started from its own terminal like the real one.
  static void Helper(string d){ string data=Path.Combine(d,"data4"); Directory.CreateDirectory(data); foreach(var f in Directory.GetFiles(data)) File.Delete(f);
    var all=new[]{"Gm4Tft","Gm4Helper"}; foreach(var n in all) File.Copy(Path.Combine(d,"GmlFakeApp.exe"),Path.Combine(d,n+".exe"),true);
    Func<string,string,Process> term=(n,x)=>Process.Start(new ProcessStartInfo("cmd.exe","/d /c \"\""+Path.Combine(d,n+".exe")+"\" "+x+"\""){UseShellExecute=false,CreateNoWindow=true});
    Func<Process> tft=()=>Process.Start(new ProcessStartInfo(Path.Combine(d,"Gm4Tft.exe")){UseShellExecute=false});
    var c=new Config{DetectSteam=false,PollSeconds=1,CloseHelper=true,HelperDelay=4,TftNames=new[]{"Gm4Tft"},RiotClientNames=new string[0],HelperPrograms=new[]{"Gm4Helper"},HelperBrowsers=new string[0],HelperMark="gml-test-mark",HelperPort=18737};
    var e=new Engine(data){Cfg=c}; Process mine=null,other=null; try{ mine=term("Gm4Helper","serve 18737 gml-test-mark"); other=term("Gm4Helper","serve 18738 something-else"); e.Start();
      var g=tft(); Thread.Sleep(6000); Ok("helper left alone during TFT",Count("Gm4Helper")==2&&!mine.HasExited);
      g.Kill(); Ok("helper and its terminal closed after TFT",mine.WaitForExit(14000)&&Count("Gm4Helper")==1); Ok("other terminal left open",!other.HasExited);
      Ok("helper logged as closed",Until(()=>File.Exists(e.LogPath)&&File.ReadAllText(e.LogPath).Contains("TFT Item Helper: closed after TFT"),6));
      g=tft(); Thread.Sleep(2500); g.Kill(); Ok("already closed helper is logged",Until(()=>File.ReadAllText(e.LogPath).Contains("TFT Item Helper: was not open"),10));
      c.CloseHelper=false; mine=term("Gm4Helper","serve 18737 gml-test-mark"); g=tft(); Thread.Sleep(2500); g.Kill(); Thread.Sleep(8000); Ok("helper setting off closes nothing",!mine.HasExited);
    } finally{ e.Stop(); foreach(var n in all) foreach(var p in Process.GetProcessesByName(n)) p.Kill(); } }
  static void Main(string[] a){ string d=a[0];
    if(a[1]=="ui"){ desk=CreateDesktop("GmlTestDesk",IntPtr.Zero,IntPtr.Zero,0,0x1FF,IntPtr.Zero); string exe=Path.Combine(d,"GameModeLite.exe"),d1=Path.Combine(d,"u1"),d2=Path.Combine(d,"u2");
      foreach(var x in new[]{d1,d2}){ if(Directory.Exists(x)) Directory.Delete(x,true); Directory.CreateDirectory(x);} 
      File.WriteAllText(Path.Combine(d2,"settings.ini"),"detectsteam=0\r\n"+string.Concat(Config.Defaults().Games.Select(x=>"game="+x+"\r\n")));
      var p=Go(exe,d1); try{ Ok("first run opens Settings",Until(()=>Win(p.Id)!=IntPtr.Zero,15)); PostMessage(Win(p.Id),0x10,IntPtr.Zero,IntPtr.Zero);
        Ok("cancel closes window, app stays",Until(()=>Win(p.Id)==IntPtr.Zero,5)&&!p.HasExited); Thread.Sleep(4000); Ok("cancelled first run saves and closes nothing",!File.Exists(Path.Combine(d1,"settings.ini"))&&!File.Exists(Path.Combine(d1,"log.txt"))); } finally{ p.Kill(); }
      p=Go(exe,d2); try{ Thread.Sleep(2500); Ok("later runs start silently",Win(p.Id)==IntPtr.Zero&&!p.HasExited); var q=Go(exe,d2); Ok("second launch exits",q.WaitForExit(8000)); Ok("second launch opens Settings in first",Until(()=>Win(p.Id)!=IntPtr.Zero,10));
        IntPtr save=IntPtr.Zero; EnumChildWindows(Win(p.Id),(h,l)=>{ if(Text(h)=="Save") save=h; return true;},IntPtr.Zero); File.Delete(Path.Combine(d2,"settings.ini")); PostMessage(save,0xF5,IntPtr.Zero,IntPtr.Zero);
        Ok("Save button writes settings",Until(()=>File.Exists(Path.Combine(d2,"settings.ini"))&&Win(p.Id)==IntPtr.Zero,8)); Ok("saved list still empty",!File.ReadAllText(Path.Combine(d2,"settings.ini")).Contains("close=")); } finally{ p.Kill(); } CloseDesktop(desk); return; }
    if(a[1]=="riot"){ Riot(d); return; } if(a[1]=="helper"){ Helper(d); return; }
    string data=Path.Combine(d,"data2"); Directory.CreateDirectory(data); foreach(var f in Directory.GetFiles(data)) File.Delete(f);
    foreach(var n in new[]{"Gm2App","Gm2Game"}) File.Copy(Path.Combine(d,"GmlFakeApp.exe"),Path.Combine(d,n+".exe"),true);
    Func<string,Process> run=n=>Process.Start(new ProcessStartInfo(Path.Combine(d,n+".exe")){UseShellExecute=false});
    var c=new Config{DetectSteam=false,PollSeconds=1,ReopenDelay=2}; c.Games.Add("Gm2Game"); c.Apps.Add(new AppRule{Name="Gm2App",Force=true});
    run("Gm2App"); var e=new Engine(data){Cfg=c}; e.Start(); var g=run("Gm2Game"); Ok("closed on game start",Until(()=>Count("Gm2App")==0,10)); Thread.Sleep(1000);
    e.Paused=true; Thread.Sleep(5000); Ok("pause mid-game does not reopen apps",Count("Gm2App")==0);
    g.Kill(); Ok("still reopens after game while paused",Until(()=>Count("Gm2App")==1,10)); Thread.Sleep(5500);
    g=run("Gm2Game"); Thread.Sleep(3000); Ok("paused: new game closes nothing",Count("Gm2App")==1);
    e.Paused=false; Until(()=>Count("Gm2App")==0,10); Thread.Sleep(1000); e.ReopenNow(); Ok("reopen mid-game",Until(()=>Count("Gm2App")==1,10)); Thread.Sleep(7500); Ok("stays open for rest of game",Count("Gm2App")==1&&e.Status.StartsWith("Apps left open"));
    g.Kill(); Until(()=>e.Status=="Watching for games",8); g=run("Gm2Game"); Until(()=>Count("Gm2App")==0,10); Thread.Sleep(700);
    string x1=Path.Combine(d,"Gm2App.exe"); Thread.Sleep(500); File.Move(x1,x1+".off"); g.Kill(); Ok("failed reopen is remembered",Until(()=>File.Exists(e.LogPath)&&File.ReadAllText(e.LogPath).Contains("could not reopen"),10)&&File.Exists(Path.Combine(data,"pending.txt")));
    File.Move(x1+".off",x1); Thread.Sleep(500); e.ReopenNow(); Ok("retry works",Until(()=>Count("Gm2App")==1,10)); e.Stop(); Ok("pending cleared",!File.Exists(Path.Combine(data,"pending.txt")));
    foreach(var n in new[]{"Gm2App","Gm2Game"}) foreach(var p in Process.GetProcessesByName(n)) p.Kill(); }
}
