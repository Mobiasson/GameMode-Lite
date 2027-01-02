// GameMode Lite: closes chosen background apps when a game starts and reopens them afterwards.
// Games are detected by process name and Steam's RunningAppID only; game processes are never opened.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GameModeLite
{
    public class AppRule
    {
        public string Name;
        public bool Reopen = true;
        public bool Force;
    }

    public class Config
    {
        public List<AppRule> Apps = new List<AppRule>();
        public List<string> Games = new List<string>();
        public List<int> IgnoreSteam = new List<int>();
        public bool DetectSteam = true;
        public int PollSeconds = 3;
        public int ReopenDelay = 120; // TFT and LoL end their game process between matches

        // Closing the Riot Client and TFT Item Helper once TFT is closed. Kept apart from the close list, where Riot stays blocked.
        // TFT has its own client, which stays open between matches. Vanguard is never closed: that would need a restart.
        public bool CloseRiot, CloseHelper;
        public int AfterTftDelay = 30; // time for TFT to finish closing, or to be started again
        public int HelperDelay = 10; // shorter, or the user has closed it by hand before this does
        public string[] TftNames = { "TFTClient", "TFTClient-Win64-Shipping" };
        public string[] OtherRiotGames = { "LeagueClient", "LeagueClientUx", "League of Legends", "VALORANT", "VALORANT-Win64-Shipping", "LoR" };
        public string[] RiotClientNames = { "RiotClientServices", "Riot Client", "RiotClientCrashHandler" };
        public string[] HelperPrograms = { "python", "pythonw" }, HelperBrowsers = { "chrome", "msedge" };
        public string HelperMark = @"\TFTItemHelper\tft_helper.py", HelperWindowMark = @"\TFTItemHelper\window-profile";
        public int HelperPort = 8737;

        // Never offered and never closed, even if typed into the config file.
        static readonly HashSet<string> Blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "GameModeLite", "explorer", "dwm", "csrss", "winlogon", "wininit", "services", "lsass", "svchost",
            "system", "idle", "registry", "smss", "fontdrvhost", "sihost", "taskhostw", "ctfmon", "conhost",
            "RuntimeBroker", "audiodg", "SecurityHealthSystray", "SecurityHealthService", "MsMpEng", "NisSrv",
            "Malwarebytes", "MBAMService", "mbamtray", "vgc", "vgtray", "vgm", "EasyAntiCheat", "BEService",
            "faceitservice", "faceit", "steam", "steamwebhelper", "steamservice", "Riot Client",
            "RiotClientServices", "RiotClientCrashHandler", "LeagueClient", "LeagueClientUx",
            "lghub", "lghub_agent", "lghub_system_tray", "lghub_updater", "NVDisplay.Container", "nvcontainer",
            "RtkAudUService64", "atieclxx", "atiesrxx", "AMDRSServ", "claude"
        };

        public bool IsBlocked(string name)
        {
            return Blocked.Contains(name) || Games.Contains(name, StringComparer.OrdinalIgnoreCase);
        }

        public static Config Defaults()
        {
            var c = new Config();
            c.Games.AddRange(new[] { "TFTClient-Win64-Shipping", "League of Legends", "VALORANT-Win64-Shipping", "dota2", "cs2" });
            c.IgnoreSteam.Add(431960); // Wallpaper Engine
            c.Apps.Add(new AppRule { Name = "keeperpasswordmanager", Force = true });
            c.Apps.Add(new AppRule { Name = "NVIDIA Overlay", Force = true });
            return c;
        }

        public static string CleanName(string s)
        {
            s = s.Trim();
            return s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? s.Substring(0, s.Length - 4) : s;
        }

        public static Config Load(string path)
        {
            var c = new Config();
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                int eq = line.IndexOf('=');
                if (line.StartsWith("#") || eq < 1) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant(), val = line.Substring(eq + 1).Trim();
                int n;
                if (key == "game" && val != "") c.Games.Add(CleanName(val));
                else if (key == "close" && val != "")
                {
                    var p = val.Split('|').Select(x => x.Trim()).ToArray();
                    c.Apps.Add(new AppRule { Name = CleanName(p[0]), Reopen = p.Contains("reopen"), Force = p.Contains("force") });
                }
                else if (key == "detectsteam") c.DetectSteam = val == "1";
                else if (key == "closeriot") c.CloseRiot = val == "1";
                else if (key == "closetfthelper") c.CloseHelper = val == "1";
                else if (key == "ignoresteam" && int.TryParse(val, out n)) c.IgnoreSteam.Add(n);
                else if (key == "reopendelay" && int.TryParse(val, out n)) c.ReopenDelay = Math.Max(0, n);
                else if (key == "pollseconds" && int.TryParse(val, out n)) c.PollSeconds = Math.Max(1, n);
            }
            return c;
        }

        public void Save(string path)
        {
            var l = new List<string> { "# GameMode Lite settings" };
            l.AddRange(Games.Select(g => "game=" + g));
            l.AddRange(Apps.Select(a => "close=" + a.Name + (a.Reopen ? "|reopen" : "") + (a.Force ? "|force" : "")));
            l.Add("detectsteam=" + (DetectSteam ? "1" : "0"));
            l.Add("closeriot=" + (CloseRiot ? "1" : "0"));
            l.Add("closetfthelper=" + (CloseHelper ? "1" : "0"));
            l.AddRange(IgnoreSteam.Select(i => "ignoresteam=" + i));
            l.Add("reopendelay=" + ReopenDelay);
            l.Add("pollseconds=" + PollSeconds);
            File.WriteAllLines(path, l, Encoding.UTF8);
        }
    }

    // How to start an app again.
    public class Launch
    {
        public string Name, Exe = "", Args = "", Aumid = "";

        static string Enc(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s)); }
        static string Dec(string s) { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); }
        public string Serialize() { return string.Join(",", new[] { Name, Exe, Args, Aumid }.Select(Enc)); }
        public static Launch Parse(string line)
        {
            var p = line.Split(',').Select(Dec).ToArray();
            return new Launch { Name = p[0], Exe = p[1], Args = p[2], Aumid = p[3] };
        }
    }

    public static class Native
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetApplicationUserModelId(IntPtr h, ref int len, StringBuilder sb);

        // Store-app identity, or "" for ordinary programs.
        public static string GetAumid(int pid)
        {
            var h = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
            if (h == IntPtr.Zero) return "";
            try
            {
                int len = 512;
                var sb = new StringBuilder(len);
                return GetApplicationUserModelId(h, ref len, sb) == 0 ? sb.ToString() : "";
            }
            finally { CloseHandle(h); }
        }

        [ComImport, Guid("2e941141-7f97-4756-ba1d-9decde894a3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IApplicationActivationManager
        {
            [PreserveSig]
            int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string aumid, [MarshalAs(UnmanagedType.LPWStr)] string args, int options, out int pid);
        }
        [ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
        class ApplicationActivationManager { }

        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr h, int index);

        // Minimizes an app's normal window without taking focus. Overlays have no title bar and are left alone.
        public static bool Minimize(string name)
        {
            bool done = false;
            foreach (var p in Process.GetProcessesByName(name))
                using (p)
                {
                    var h = p.MainWindowHandle;
                    if (h == IntPtr.Zero || !IsWindowVisible(h) || (GetWindowLong(h, -16) & 0xC00000) != 0xC00000) continue;
                    ShowWindow(h, 7); // SW_SHOWMINNOACTIVE
                    done = true;
                }
            return done;
        }

        public static void Activate(string aumid, string args)
        {
            int pid;
            int hr = ((IApplicationActivationManager)new ApplicationActivationManager()).ActivateApplication(aumid, args, 2, out pid);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
        }
    }

    public class Engine
    {
        public volatile Config Cfg;
        public volatile bool Paused;
        public volatile string Status = "Watching for games";
        public Action<string> Notify = delegate { };

        readonly string pendingPath, logPath;
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly int session = Process.GetCurrentProcess().SessionId;
        List<Launch> pending = new List<Launch>();
        Thread thread;
        volatile bool stop, manualOn, reopenNow;
        bool active, suppressed;
        bool gameGone = true; // no game was running at the last look
        string lastGame;
        DateTime lastSeen;
        readonly TftWatch riotTft = new TftWatch(), helperTft = new TftWatch();

        public Engine(string dir)
        {
            pendingPath = Path.Combine(dir, "pending.txt");
            logPath = Path.Combine(dir, "log.txt");
        }

        public string LogPath { get { return logPath; } }

        public void Start()
        {
            // Left over from a crash or shutdown: restore those apps once no game is running.
            try
            {
                if (File.Exists(pendingPath)) pending = File.ReadAllLines(pendingPath).Where(l => l != "").Select(Launch.Parse).ToList();
            }
            catch (Exception ex) { Log("Could not read pending list: " + ex.Message); }
            if (pending.Count > 0) { active = true; lastSeen = DateTime.UtcNow; }
            thread = new Thread(Loop) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        public void Stop() { stop = true; wake.Set(); thread.Join(20000); }
        public void CloseNow() { reopenNow = false; manualOn = true; wake.Set(); }
        public void ReopenNow() { manualOn = false; reopenNow = true; wake.Set(); }

        public void Log(string s)
        {
            try
            {
                var f = new FileInfo(logPath);
                if (f.Exists && f.Length > 200000) f.Delete();
                File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        void Loop()
        {
            while (!stop)
            {
                try { Tick(); } catch (Exception ex) { Log("Error: " + ex); }
                try { TickTft(); } catch (Exception ex) { Log("Error: " + ex); }
                wake.WaitOne(Cfg.PollSeconds * 1000);
            }
            if (pending.Count > 0) Restore();
        }

        // Steam leaves RunningAppID set if it crashes, so it only counts while Steam is open.
        static bool SteamRunning()
        {
            var ps = Process.GetProcessesByName("steam");
            foreach (var p in ps) p.Dispose();
            return ps.Length > 0;
        }

        string FindGame()
        {
            var c = Cfg;
            if (c.DetectSteam)
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    int id = k == null ? 0 : Convert.ToInt32(k.GetValue("RunningAppID", 0));
                    if (id != 0 && !c.IgnoreSteam.Contains(id) && SteamRunning()) return "Steam game " + id;
                }
            }
            string found = null;
            foreach (var p in Process.GetProcesses())
            {
                if (found == null && c.Games.Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase)) found = p.ProcessName;
                p.Dispose();
            }
            return found;
        }

        void Tick()
        {
            string game = manualOn ? "manual mode" : FindGame();
            if (reopenNow)
            {
                reopenNow = false;
                suppressed = game != null; // leave apps open until this game ends
                if (active || pending.Count > 0) Restore();
            }
            if (game == null || manualOn) suppressed = false;
            if (game != null && !suppressed && (active || manualOn || !Paused))
            {
                lastSeen = DateTime.UtcNow;
                // Another game soon after the first counts as a new start, or apps opened in between would stay open.
                // The same game coming back is only the next match.
                if (!active || (gameGone && game != lastGame)) CloseAll(game);
                lastGame = game;
                Status = "Active: " + game;
            }
            else if (active)
            {
                double left = Cfg.ReopenDelay - (DateTime.UtcNow - lastSeen).TotalSeconds;
                if (left <= 0) Restore(); else Status = "Game ended, reopening in " + (int)left + " s";
            }
            else Status = Paused ? "Paused" : suppressed ? "Apps left open until this game ends" : "Watching for games";
            gameGone = game == null;
        }

        // What to close after TFT. Games are only looked up by name.
        void TickTft()
        {
            var c = Cfg;
            if (Paused) { riotTft.Seen = helperTft.Seen = false; return; }
            if (!c.CloseRiot && !c.CloseHelper) return;
            var running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses()) { running.Add(p.ProcessName); p.Dispose(); }
            bool tft = c.TftNames.Any(running.Contains);
            if (riotTft.Ended(c.CloseRiot, tft, c.OtherRiotGames.Any(running.Contains), c.AfterTftDelay)) CloseRiotClient(c);
            // Saving a match can take a while, so this must not hold up the rest.
            if (helperTft.Ended(c.CloseHelper, tft, false, c.HelperDelay))
                new Thread(() => { try { CloseTftHelper(c); } catch (Exception ex) { Log("TFT Item Helper: " + ex.Message); } }) { IsBackground = true }.Start();
        }

        // Says once that TFT has been closed for long enough.
        class TftWatch
        {
            public bool Seen;
            DateTime last;
            public bool Ended(bool on, bool tft, bool wait, int delay)
            {
                if (!on) Seen = false;
                else if (tft) Seen = true;
                if (!Seen) return false;
                if (tft || wait) { last = DateTime.UtcNow; return false; }
                if ((DateTime.UtcNow - last).TotalSeconds < delay) return false;
                Seen = false;
                return true;
            }
        }

        // The helper is asked to stop and never ended by force, so it can save a match recording.
        // Its terminal closes by itself when the helper stops. Other terminals are not touched.
        void CloseTftHelper(Config c)
        {
            Func<List<Info>> helpers = () => c.HelperPrograms.SelectMany(Query).Where(i => Has(i.Cmd, c.HelperMark)).ToList();
            bool found = helpers().Count > 0;
            if (found)
                try
                {
                    var r = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + c.HelperPort + "/api/act");
                    r.Method = "POST"; r.ContentType = "application/json"; r.Timeout = 5000; r.Proxy = null;
                    var body = Encoding.ASCII.GetBytes("{\"do\": \"quit\"}");
                    using (var s = r.GetRequestStream()) s.Write(body, 0, body.Length);
                    r.GetResponse().Close();
                }
                catch (WebException) { } // closing its window below also stops it
            foreach (var i in c.HelperBrowsers.SelectMany(Query).Where(i => Has(i.Cmd, c.HelperWindowMark)))
                try { using (var p = Process.GetProcessById(i.Pid)) p.CloseMainWindow(); }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
            if (!found) { Log("TFT Item Helper: was not open"); return; }
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 60000 && helpers().Count > 0) Thread.Sleep(1000);
            Log("TFT Item Helper: " + (helpers().Count == 0 ? "closed after TFT" : "still open"));
        }

        static bool Has(string s, string part) { return s != null && s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }

        void CloseRiotClient(Config c)
        {
            var procs = c.RiotClientNames.SelectMany(n => Process.GetProcessesByName(n)).Where(p => p.SessionId == session).ToList();
            if (procs.Count == 0) return;
            bool asked = false;
            foreach (var p in procs) try { asked |= p.CloseMainWindow(); } catch (InvalidOperationException) { }
            if (asked) WaitGone(procs, 4000);
            // It stays in the background without a window, so asking is not enough.
            foreach (var p in procs)
                try { if (!p.HasExited) p.Kill(); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { } // reported below if it is still open
            WaitGone(procs, 3000);
            bool gone = procs.All(Exited);
            foreach (var p in procs) p.Dispose();
            Log("Riot Client: " + (gone ? "closed after TFT" : "could not be fully closed"));
        }

        void SavePending()
        {
            if (pending.Count == 0) File.Delete(pendingPath);
            else File.WriteAllLines(pendingPath, pending.Select(p => p.Serialize()));
        }

        void CloseAll(string reason)
        {
            active = true;
            Log("Started: " + reason);
            var c = Cfg;
            int closed = 0;
            foreach (var a in c.Apps)
            {
                if (c.IsBlocked(a.Name)) { Log(a.Name + ": protected, skipped"); continue; }
                try { if (CloseApp(a)) closed++; }
                catch (Exception ex) { Log(a.Name + ": " + ex.Message); }
            }
            if (closed > 0) Notify("Closed " + closed + " background app" + (closed == 1 ? "" : "s"));
        }

        class Info { public int Pid, Parent; public string Path, Cmd; }

        List<Info> Query(string name)
        {
            var list = new List<Info>();
            string q = "SELECT ProcessId,ParentProcessId,ExecutablePath,CommandLine FROM Win32_Process WHERE SessionId=" + session +
                " AND Name='" + (name + ".exe").Replace("\\", "\\\\").Replace("'", "\\'") + "'";
            using (var s = new ManagementObjectSearcher(q))
            using (var r = s.Get())
                foreach (ManagementObject o in r)
                    using (o)
                        list.Add(new Info
                        {
                            Pid = Convert.ToInt32(o["ProcessId"]), Parent = Convert.ToInt32(o["ParentProcessId"]),
                            Path = o["ExecutablePath"] as string, Cmd = o["CommandLine"] as string
                        });
            return list;
        }

        public static string ArgsOf(string cmd)
        {
            if (string.IsNullOrEmpty(cmd)) return "";
            cmd = cmd.TrimStart();
            int end = cmd.StartsWith("\"") ? cmd.IndexOf('"', 1) + 1 : cmd.IndexOf(' ');
            return end <= 0 ? "" : cmd.Substring(end).Trim();
        }

        bool CloseApp(AppRule a)
        {
            var infos = Query(a.Name);
            if (infos.Count == 0) return false;
            var pids = new HashSet<int>(infos.Select(i => i.Pid));
            var roots = infos.Where(i => !pids.Contains(i.Parent)).ToList();
            var launches = new List<Launch>();
            if (a.Reopen)
            {
                foreach (var r in roots)
                {
                    if (string.IsNullOrEmpty(r.Path)) { Log(a.Name + ": runs as administrator, skipped"); return false; }
                    var l = new Launch { Name = a.Name, Exe = r.Path, Args = ArgsOf(r.Cmd), Aumid = Native.GetAumid(r.Pid) };
                    if (l.Aumid == "" && r.Path.IndexOf("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase) >= 0)
                    { Log(a.Name + ": could not work out how to reopen it, skipped"); return false; }
                    if (!launches.Any(x => x.Exe == l.Exe && x.Args == l.Args)) launches.Add(l);
                }
                pending.RemoveAll(x => x.Name.Equals(a.Name, StringComparison.OrdinalIgnoreCase));
                pending.AddRange(launches);
                SavePending(); // saved first, so a crash cannot lose track of a closed app
            }

            var procs = new List<Process>();
            foreach (var i in roots.Concat(infos.Except(roots)))
            {
                try
                {
                    var p = Process.GetProcessById(i.Pid);
                    if (p.ProcessName.Equals(a.Name, StringComparison.OrdinalIgnoreCase)) procs.Add(p); else p.Dispose();
                }
                catch (ArgumentException) { }
            }
            bool asked = false;
            foreach (var p in procs) try { asked |= p.CloseMainWindow(); } catch (InvalidOperationException) { }
            if (asked) WaitGone(procs, 4000);
            if (a.Force)
            {
                foreach (var p in procs)
                    try { if (!p.HasExited) p.Kill(); }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception ex) { Log(a.Name + ": " + ex.Message); }
                WaitGone(procs, 3000);
            }
            bool gone = procs.All(Exited);
            foreach (var p in procs) p.Dispose();
            Log(a.Name + (gone ? ": closed" : a.Force ? ": could not be fully closed" : ": still open (Force is off)"));
            if (!gone && !a.Force)
            {
                foreach (var l in launches) pending.Remove(l);
                SavePending();
            }
            return gone;
        }

        static bool Exited(Process p)
        {
            try { return p.HasExited; }
            catch (InvalidOperationException) { return true; }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }

        static void WaitGone(List<Process> ps, int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms && !ps.All(Exited)) Thread.Sleep(100);
        }

        void Restore()
        {
            var running = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses()) { if (p.SessionId == session) running.Add(p.ProcessName); p.Dispose(); }
            int n = 0;
            var failed = new List<Launch>();
            foreach (var l in pending)
            {
                if (running.Contains(l.Name)) { Log(l.Name + ": already running"); continue; }
                try
                {
                    if (l.Aumid != "") Native.Activate(l.Aumid, l.Args);
                    else Process.Start(new ProcessStartInfo(l.Exe, l.Args) { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Minimized, WorkingDirectory = Path.GetDirectoryName(l.Exe) });
                    Log(l.Name + ": reopened");
                    n++;
                    // One app at a time: wait briefly for its window and tuck it away.
                    var sw = Stopwatch.StartNew();
                    while (!stop && sw.ElapsedMilliseconds < 5000 && !Native.Minimize(l.Name)) Thread.Sleep(100);
                }
                catch (Exception ex) { failed.Add(l); Log(l.Name + ": could not reopen: " + ex.Message); Notify("Could not reopen " + l.Name + ". Use Reopen apps now to try again."); }
            }
            pending = failed;
            SavePending();
            active = false;
            Status = "Watching for games";
            if (n > 0) Notify("Reopened " + n + " app" + (n == 1 ? "" : "s"));
        }
    }

    public class SettingsForm : Form
    {
        public bool Quiet;
        protected override bool ShowWithoutActivation { get { return Quiet; } }
        public Config Result;
        readonly DataGridView grid = new DataGridView();
        readonly TextBox games = new TextBox();
        readonly CheckBox steam = new CheckBox();
        readonly CheckBox riot = new CheckBox();
        readonly CheckBox helper = new CheckBox();
        readonly NumericUpDown delay = new NumericUpDown();
        readonly Config old;

        public SettingsForm(Config c)
        {
            old = c;
            Text = "GameMode Lite";
            Font = new Font("Segoe UI", 9.5f);
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(640, 610);
            MinimumSize = new Size(560, 520);
            StartPosition = FormStartPosition.CenterScreen;
            Icon = Tray.LoadIcon(SystemInformation.IconSize);

            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 105));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            t.Controls.Add(Lbl("Tick what to close while you play. Force ends an app that will not close by itself; unsaved work in it is lost."));

            grid.Dock = DockStyle.Fill;
            grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.BackgroundColor = SystemColors.Window;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Close", FillWeight = 14 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "App", ReadOnly = true, FillWeight = 48 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Memory (MB)", ReadOnly = true, FillWeight = 24, ValueType = typeof(int) });
            grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Reopen", FillWeight = 17 });
            grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Force", FillWeight = 14 });
            t.Controls.Add(grid);

            t.Controls.Add(Lbl("Games to watch for, one process name per line (Steam games are found automatically):"));
            games.Multiline = true;
            games.ScrollBars = ScrollBars.Vertical;
            games.Dock = DockStyle.Fill;
            games.Lines = c.Games.ToArray();
            t.Controls.Add(games);

            var opts = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            steam.Text = "Detect Steam games"; steam.AutoSize = true; steam.Checked = c.DetectSteam;
            steam.Margin = new Padding(3, 6, 24, 3);
            delay.Maximum = 3600; delay.Width = 70; delay.Value = Math.Min(3600, c.ReopenDelay);
            opts.Controls.Add(steam);
            opts.Controls.Add(new Label { Text = "Seconds to wait before reopening:", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
            opts.Controls.Add(delay);
            t.Controls.Add(opts);

            riot.Text = "Close the Riot Client when TFT closes (Vanguard is left alone)"; riot.AutoSize = true; riot.Checked = c.CloseRiot;
            t.Controls.Add(riot);
            helper.Text = "Close TFT Item Helper and its terminal when TFT closes"; helper.AutoSize = true; helper.Checked = c.CloseHelper;
            t.Controls.Add(helper);

            var btns = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
            var save = new Button { Text = "Save", AutoSize = true };
            save.Click += delegate { Result = Build(); DialogResult = DialogResult.OK; Close(); };
            btns.Controls.Add(cancel);
            btns.Controls.Add(save);
            t.Controls.Add(btns);
            Controls.Add(t);
            ResumeLayout(true);
            grid.RowTemplate.Height = Font.Height + 8;
            CancelButton = cancel;
            Fill(c);
        }

        static Label Lbl(string s) { return new Label { Text = s, AutoSize = true, Margin = new Padding(3, 6, 3, 6) }; }

        void Fill(Config c)
        {
            var mem = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            int session = Process.GetCurrentProcess().SessionId;
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            foreach (var p in Process.GetProcesses())
            {
                using (p)
                {
                    try
                    {
                        if (p.SessionId != session || c.IsBlocked(p.ProcessName)) continue;
                        long m;
                        if (!mem.TryGetValue(p.ProcessName, out m))
                        {
                            // Hides Windows' own programs and anything we have no right to close.
                            if (p.MainModule.FileName.StartsWith(win, StringComparison.OrdinalIgnoreCase)) continue;
                        }
                        mem[p.ProcessName] = m + p.PrivateMemorySize64;
                    }
                    catch (System.ComponentModel.Win32Exception) { }
                    catch (InvalidOperationException) { }
                }
            }
            foreach (var a in c.Apps) if (!mem.ContainsKey(a.Name)) mem[a.Name] = 0;
            foreach (var kv in mem.OrderByDescending(k => c.Apps.Any(a => Same(a.Name, k.Key))).ThenByDescending(k => k.Value))
            {
                var r = c.Apps.FirstOrDefault(a => Same(a.Name, kv.Key));
                grid.Rows.Add(r != null, kv.Key, (int)(kv.Value / 1048576), r == null || r.Reopen, r != null && r.Force);
            }
        }

        static bool Same(string a, string b) { return a.Equals(b, StringComparison.OrdinalIgnoreCase); }

        public Config Build()
        {
            grid.EndEdit();
            var c = new Config { PollSeconds = old.PollSeconds, IgnoreSteam = old.IgnoreSteam, DetectSteam = steam.Checked, CloseRiot = riot.Checked, CloseHelper = helper.Checked, ReopenDelay = (int)delay.Value };
            c.Games.AddRange(games.Lines.Select(Config.CleanName).Where(x => x != "").Distinct(StringComparer.OrdinalIgnoreCase));
            foreach (DataGridViewRow r in grid.Rows)
                if ((bool)r.Cells[0].Value)
                    c.Apps.Add(new AppRule { Name = (string)r.Cells[1].Value, Reopen = (bool)r.Cells[3].Value, Force = (bool)r.Cells[4].Value });
            return c;
        }
    }

    public class Tray : ApplicationContext
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        readonly NotifyIcon icon = new NotifyIcon();
        readonly Engine engine;
        readonly string cfgPath;
        readonly Control ui = new Control();
        readonly ToolStripMenuItem pause = new ToolStripMenuItem("Pause") { CheckOnClick = true };
        readonly RegisteredWaitHandle showWait;
        SettingsForm open;

        public Tray(string dir, EventWaitHandle show)
        {
            cfgPath = Path.Combine(dir, "settings.ini");
            engine = new Engine(dir);
            var h = ui.Handle; // creates the handle so other threads can post to it
            engine.Notify = s => { if (ui.IsHandleCreated) ui.BeginInvoke((Action)(() => icon.ShowBalloonTip(3000, "GameMode Lite", s, ToolTipIcon.None))); };

            var menu = new ContextMenuStrip();
            var status = new ToolStripMenuItem { Enabled = false };
            pause.Click += delegate { if (Ready()) engine.Paused = pause.Checked; else pause.Checked = engine.Paused; };
            var auto = new ToolStripMenuItem("Start with Windows");
            auto.Click += delegate
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (auto.Checked) k.DeleteValue("GameModeLite", false);
                    else k.SetValue("GameModeLite", "\"" + Application.ExecutablePath + "\"");
            };
            menu.Items.Add(status);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Close apps now", null, delegate { if (Ready()) engine.CloseNow(); });
            menu.Items.Add("Reopen apps now", null, delegate { engine.ReopenNow(); });
            menu.Items.Add(pause);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Settings...", null, delegate { Settings(); });
            menu.Items.Add("View log", null, delegate { if (!File.Exists(engine.LogPath)) engine.Log("Nothing has happened yet"); Process.Start("notepad.exe", "\"" + engine.LogPath + "\""); });
            menu.Items.Add(auto);
            menu.Items.Add("Exit", null, delegate { if (open != null) open.Close(); showWait.Unregister(null); icon.Visible = false; engine.Stop(); ExitThread(); });
            menu.Opening += delegate
            {
                status.Text = engine.Status;
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) auto.Checked = k != null && ("\"" + Application.ExecutablePath + "\"").Equals(k.GetValue("GameModeLite") as string, StringComparison.OrdinalIgnoreCase);
            };
            icon.Icon = LoadIcon(SystemInformation.SmallIconSize);
            icon.Text = "GameMode Lite";
            icon.ContextMenuStrip = menu;
            icon.DoubleClick += delegate { Settings(); };
            icon.Visible = true;

            // Starting the program again opens Settings in the copy that is already running.
            showWait = ThreadPool.RegisterWaitForSingleObject(show, delegate { ui.BeginInvoke((Action)Settings); }, null, -1, false);

            // Nothing is closed until the user has saved settings once.
            bool first = !File.Exists(cfgPath);
            engine.Cfg = first ? Config.Defaults() : Config.Load(cfgPath);
            engine.Paused = pause.Checked = first;
            engine.Start();
            if (first) ui.BeginInvoke((Action)Settings);
        }

        // The default list is only a suggestion until the user has saved it.
        bool Ready()
        {
            if (File.Exists(cfgPath)) return true;
            Settings();
            return false;
        }

        void Settings()
        {
            if (open != null) { open.Activate(); return; }
            using (open = new SettingsForm(engine.Cfg))
                if (open.ShowDialog() == DialogResult.OK)
                {
                    try { 
                        bool firstSave = !File.Exists(cfgPath);
                        open.Result.Save(cfgPath);
                        engine.Cfg = open.Result;
                        if (firstSave) engine.Paused = pause.Checked = false;
                    }
                    catch (Exception ex) { MessageBox.Show("Could not save settings: " + ex.Message, "GameMode Lite"); }
                }
            open = null;
        }

        public static Icon LoadIcon(Size size)
        {
            using (var st = typeof(Tray).Assembly.GetManifestResourceStream("icon.ico")) return new Icon(st, size);
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            string dir = args.Length == 2 && args[0] == "--dir" ? Path.GetFullPath(args[1]) : AppDomain.CurrentDomain.BaseDirectory;
            string id = "GameModeLite_" + dir.TrimEnd('\\').ToLowerInvariant().Replace('\\', '_');
            bool mine;
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, id + "_show"))
            using (new Mutex(true, id, out mine))
            {
                if (!mine) { show.Set(); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new Tray(dir, show));
            }
        }
    }
}
