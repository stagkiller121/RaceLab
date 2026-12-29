using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using ColossalFramework.Plugins;
using ColossalFramework.UI;
using UnityEngine;
using Debug = UnityEngine.Debug;
namespace CitiesStreetRacing {
 // ---- the crash recorder ("black box"): a hard crash kills the game before any mod can write, so RaceLab records as it
 // goes and writes the report at the next start.
 // While the game runs: session.txt (start, last alive, game and RaceLab versions, enabled mods), steps.log (each step as
 // it happens: enabled, city loading, patches, freezes), errors.log (every error and exception from any mod, at once),
 // recent_log.txt (the last 400 log lines, every 2 s). A watchdog thread notes when the main thread stops for over 10 s.
 // At the next start, if the last session never ended cleanly: a crash report folder with all of it, plus Unity's own
 // crash files (error.log, crash.dmp) when it finds them, and a message in the main menu with the folder. ----
 public static class CrashRecorder {
  static readonly object gate = new object(); static bool started; static string folder; static DateTime sessionStart;
  static readonly Queue<string> recent = new Queue<string>(); static bool recentDirty; static volatile bool quitting;
  static long mainBeat; static readonly Stopwatch clock = Stopwatch.StartNew(); static System.Threading.Thread watchdog;
  static string pendingMessage; static bool hooked; static readonly List<string> mods = new List<string>();
  public static string Folder { get { return folder; } }
  static string P(string name) { return Path.Combine(folder, name); }

  // (Mod.OnEnabled: at game start for an enabled mod, or the moment it is ticked on)
  public static void Start() {
   lock (gate) { if (started && !quitting) return; started = true; quitting = false; }
   try {
    folder = Path.Combine(ColossalFramework.IO.DataLocation.localApplicationData, "RaceLab Crash Logs"); Directory.CreateDirectory(folder);
    if (File.Exists(P("session.txt"))) BuildReport(); // the last session never ended cleanly
    sessionStart = DateTime.Now; Safe(() => { File.WriteAllText(P("steps.log"), ""); File.WriteAllText(P("errors.log"), ""); File.WriteAllText(P("recent_log.txt"), ""); });
    system = Describe(); version = Version(); ListMods(); WriteSession();
    Interlocked(clock.ElapsedMilliseconds);
    if (!hooked) { hooked = true; // (once per game run, even if RaceLab is switched off and on again)
     Application.logMessageReceivedThreaded += OnLog;
     AppDomain.CurrentDomain.UnhandledException += (s, e) => Step("UNHANDLED EXCEPTION: " + e.ExceptionObject);
     GameObject host = new GameObject("RaceLab crash recorder"); UnityEngine.Object.DontDestroyOnLoad(host); host.AddComponent<Beat>();
     watchdog = new System.Threading.Thread(Watch) { IsBackground = true, Name = "RaceLab crash recorder" }; watchdog.Start(); }
    Step("RaceLab " + RaceLabBuild() + " enabled (game " + Version() + ", " + mods.Count + " mods enabled)");
   } catch (Exception e) { Debug.LogWarning("[RaceLab] crash recorder could not start: " + e.Message); }
  }
  // a clean end: the game quitting or RaceLab switched off
  public static void Stop(string why) {
   if (!started || quitting) return; quitting = true; Step(why + " - clean end");
   Safe(() => { FlushRecent(); File.Delete(P("session.txt")); });
  }
  // one step, straight to disk (survives a hard crash)
  public static void Step(string text) {
   if (folder == null) return; Safe(Noted); string line = DateTime.Now.ToString("HH:mm:ss.fff") + "  " + text + Environment.NewLine;
   lock (gate) Safe(() => File.AppendAllText(P("steps.log"), line)); }
  // What RaceLab is doing, as it happens, from any thread (v22): kept here, and written with the steps within a second by the
  // recorder's own thread, so nothing waits for the disk. When a lot happens at once only the first few are kept.
  static readonly List<string> notes = new List<string>(); static int unsaid;
  public static void Note(string text) {
   if (folder == null || quitting) return; string line = DateTime.Now.ToString("HH:mm:ss.fff") + "  - " + Short(text);
   lock (notes) { if (notes.Count >= 12) unsaid++; else notes.Add(line); } }
  static void Noted() { string all; lock (notes) { if (notes.Count == 0) return; if (unsaid > 0) notes.Add("              (and " + unsaid + " more in that second)"); all = string.Join(Environment.NewLine, notes.ToArray()) + Environment.NewLine; notes.Clear(); unsaid = 0; }
   lock (gate) File.AppendAllText(P("steps.log"), all); }
  public static string Short(string s) { s = (s ?? "").Replace('\r', ' ').Replace('\n', ' '); return s.Length > 160 ? s.Substring(0, 157) + "..." : s; }
  // One of RaceLab's own lines in the game's log: what it did.
  public static string Ours(string text) { foreach (string s in signs) if (text != null && text.StartsWith(s, StringComparison.Ordinal)) return text.Substring(s.Length); return null; }
  static readonly string[] signs = { "[RaceLab] ", "[StreetRacing] ", "[RoadDrama] " };
  static void Safe(Action a) { try { a(); } catch (Exception) { } }
  static void Interlocked(long v) { System.Threading.Interlocked.Exchange(ref mainBeat, v); }
  static string Version() { try { return BuildConfig.applicationVersion; } catch (Exception) { return "?"; } }

  // ---- the log: every line into the ring, errors at once ----
  static void OnLog(string text, string trace, LogType type) {
   if (quitting) return;
   try {
    string line = DateTime.Now.ToString("HH:mm:ss.fff") + " [" + type + "] " + text;
    bool error = type == LogType.Error || type == LogType.Exception || type == LogType.Assert;
    lock (recent) { recent.Enqueue(line); if (error && !string.IsNullOrEmpty(trace)) recent.Enqueue(trace.TrimEnd()); while (recent.Count > 400) recent.Dequeue(); recentDirty = true; }
    if (!error) { string own = Ours(text); if (own != null) Note(own); }
    if (error) lock (gate) { FileInfo f = new FileInfo(P("errors.log")); if (!f.Exists || f.Length < 4 * 1024 * 1024) File.AppendAllText(P("errors.log"), line + Environment.NewLine + (trace ?? "").TrimEnd() + Environment.NewLine); }
   } catch (Exception) { } }
  static void FlushRecent() { string[] lines; lock (recent) { if (!recentDirty) return; lines = recent.ToArray(); recentDirty = false; } File.WriteAllLines(P("recent_log.txt"), lines); }

  // ---- the watchdog: keeps the ring and the session file on disk, notes freezes ----
  static void Watch() {
   long stalledSince = -1; int tick = 0;
   while (true) {
    try {
     System.Threading.Thread.Sleep(1000); if (quitting) { stalledSince = -1; continue; } tick++;
     long now = clock.ElapsedMilliseconds, beat = System.Threading.Interlocked.Read(ref mainBeat), gap = now - beat;
     if (gap > 10000 && stalledSince < 0) { stalledSince = beat; Step("MAIN THREAD NOT RESPONDING (no frame for " + gap / 1000 + " s) - the game is frozen or busy"); }
     else if (gap < 2000 && stalledSince >= 0) { Step("main thread back after " + (now - stalledSince) / 1000 + " s"); stalledSince = -1; }
     Safe(Noted); if (tick % 2 == 0) Safe(FlushRecent);
     if (tick % 5 == 0) Safe(WriteSession);
    } catch (Exception) { } } }
  sealed class Beat : MonoBehaviour {
   float nextMods; int doing = -1;
   void Update() { Interlocked(clock.ElapsedMilliseconds); if (pendingMessage != null) ShowMessage(); SimGuard.Tell(); int d = RacerMode.Doing; if (d != doing) { doing = d; if (d >= 0) Note("racer mode: " + RacerMode.DoingText(d)); }
    if (Time.realtimeSinceStartup > nextMods) { nextMods = Time.realtimeSinceStartup + 60f; Safe(ListMods); } }
   void OnApplicationQuit() { Stop("game quit"); }
  }
  static void ListMods() {
   List<string> l = new List<string>();
   foreach (PluginManager.PluginInfo p in PluginManager.instance.GetPluginsInfo()) { if (!p.isEnabled) continue; ulong id = 0; try { id = p.publishedFileID.AsUInt64; } catch (Exception) { }
    l.Add(ModLine(Title(p), id, p.name)); if (built == "" && p.ContainsAssembly(typeof(CrashRecorder).Assembly)) Safe(() => { foreach (string f in Directory.GetFiles(p.modPath, "RaceLab.dll")) built = ", built " + File.GetLastWriteTime(f).ToString("yyyy-MM-dd HH:mm"); }); }
   l.Sort(); lock (mods) { mods.Clear(); mods.AddRange(l); } }
  // A mod as the player knows it (its own title, asked for once), and its Workshop number or its folder.
  public static string ModLine(string title, ulong id, string dir) { bool shop = id != 0 && id != ulong.MaxValue; return (string.IsNullOrEmpty(title) ? shop ? "Workshop item" : dir : title) + "  [" + (shop ? id.ToString() : "own Mods folder: " + dir) + "]"; }
  static readonly Dictionary<PluginManager.PluginInfo, string> titles = new Dictionary<PluginManager.PluginInfo, string>();
  // (Unity's thread; one that has not started yet is left alone: its folder's name until it has)
  internal static string Title(PluginManager.PluginInfo p) { string t; if (titles.TryGetValue(p, out t)) return t; if (!p.instanceCreated) return p.name; try { ICities.IUserMod m = p.userModInstance as ICities.IUserMod; t = m != null ? Short(m.Name).Trim() : ""; } catch (Exception) { t = ""; } if (t.Length == 0) t = p.name; titles[p] = t; return t; }
  // The memory in use, in MB: the scripts' own (all mods and the game's C#), and the whole game's, where the system says.
  // (System calls only: the recorder's thread asks.)
  static long most;
  static string Memory() { long own = GC.GetTotalMemory(false) >> 20, all = 0, held = 0; try { Taken(out all, out held); } catch (Exception) { }
   long big = Math.Max(all, held); if (big >= most + 1024) { if (most > 0) Note("memory in use has grown to " + big + " MB"); most = big; }
   return MemoryLine(own, all, held); }
  // (the game's own Mono knows nothing about it: Windows is asked, and Linux writes it down in a file. A Mac: not known)
  static void Taken(out long all, out long held) { all = held = 0;
   if (Plat.Os == Plat.Linux) { foreach (string l in File.ReadAllLines("/proc/self/status")) { if (l.StartsWith("VmRSS:")) all = Kb(l) >> 10; if (l.StartsWith("VmData:")) held = Kb(l) >> 10; } return; }
   if (Plat.Os == Plat.Mac) return;
   Counters c = new Counters(); c.Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Counters)); if (!K32GetProcessMemoryInfo(GetCurrentProcess(), ref c, c.Size)) return; all = (long)(c.Now.ToUInt64() >> 20); held = (long)(c.Own.ToUInt64() >> 20); }
  static long Kb(string line) { long n = 0; foreach (char c in line) if (c >= '0' && c <= '9') n = n * 10 + (c - '0'); return n; }
  [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct Counters { internal uint Size, Faults; internal UIntPtr Peak, Now, A, B, C, D, Page, PagePeak, Own; }
  [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
  [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool K32GetProcessMemoryInfo(IntPtr process, ref Counters into, uint size);
  public static string MemoryLine(long own, long all, long held) { return "memory in use: " + (all > 0 ? "the game " + all + " MB" : "the game ?") + (held > 0 ? " (set aside " + held + " MB)" : "") + ", scripts of the game and all mods " + own + " MB"; }
  // The PC and the game's version, asked for once on the main thread. The watchdog writes the session file from its own
  // thread, and Unity must not be asked there: SystemInfo.graphicsDeviceType off the main thread crashes the whole game
  // (v18 and v19 did that, five seconds after RaceLab was switched on).
  static string system = "?", version = "?";
  static string Describe() { try { return SystemInfo.operatingSystem + " (" + Application.platform + ", " + SystemInfo.graphicsDeviceType + "), " + SystemInfo.systemMemorySize + " MB RAM, " + SystemInfo.graphicsDeviceName + " " + SystemInfo.graphicsMemorySize + " MB"; } catch (Exception) { return "?"; } }
  static void WriteSession() {
   StringBuilder b = new StringBuilder();
   b.AppendLine("started " + sessionStart.ToString("yyyy-MM-dd HH:mm:ss")); b.AppendLine("last alive " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
   b.AppendLine("game " + version); b.AppendLine("RaceLab " + RaceLabBuild()); b.AppendLine("system " + system); b.AppendLine(Memory());
   lock (mods) { b.AppendLine(mods.Count + " mods enabled:"); foreach (string m in mods) b.AppendLine("  " + m); }
   lock (gate) File.WriteAllText(P("session.txt"), b.ToString()); }
  public const string Release = "v36"; static string built = ""; // (the game loads mods from memory: the file's date comes from the mod's folder, ListMods)
  static string RaceLabBuild() { return Release + built; }

  // ---- the report, at the next start ----
  static void BuildReport() {
   try {
    string session = File.ReadAllText(P("session.txt")); DateTime started = File.GetCreationTime(P("session.txt")), alive = File.GetLastWriteTime(P("session.txt"));
    foreach (string l in session.Split('\n')) { DateTime t; if (l.StartsWith("started ") && DateTime.TryParse(l.Substring(8).Trim(), out t)) started = t; if (l.StartsWith("last alive ") && DateTime.TryParse(l.Substring(11).Trim(), out t)) alive = t; }
    string dir = Path.Combine(folder, "Crash " + alive.ToString("yyyy-MM-dd HH-mm-ss")); Directory.CreateDirectory(dir);
    StringBuilder r = new StringBuilder();
    r.AppendLine("RaceLab crash report"); r.AppendLine("The last game session did not end cleanly (a crash, a freeze that was ended by force, or the game being closed from outside).");
    r.AppendLine("Session started " + started.ToString("yyyy-MM-dd HH:mm:ss") + ", last alive about " + alive.ToString("yyyy-MM-dd HH:mm:ss") + " (within 5 s).");
    r.AppendLine(); r.AppendLine("== Steps (newest last) =="); r.AppendLine(Tail(P("steps.log"), 400));
    r.AppendLine("== Errors from any mod =="); r.AppendLine(Tail(P("errors.log"), 300));
    r.AppendLine("== The last log lines before the end =="); r.AppendLine(Tail(P("recent_log.txt"), 400));
    r.AppendLine("== Session =="); r.AppendLine(session);
    // Unity's own crash files, if it wrote any during that session
    List<string> found = new List<string>(); string tmp = Path.GetTempPath(), game = ColossalFramework.IO.DataLocation.applicationBase;
    // (Windows: Unity's crash folder in the temp folder or by the game. macOS: the system's own crash reports. Linux: the system keeps core dumps itself.)
    string reports = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Library/Logs/DiagnosticReports");
    foreach (string root in Plat.Os == Plat.Mac ? new[] { reports } : new[] { Path.Combine(tmp, "Colossal Order"), Path.Combine(tmp, "Unity"), Path.Combine(tmp, "CrashReports"), game, Path.Combine(game, "Cities_Data") }) {
     try { if (!Directory.Exists(root)) continue; foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) { string n = Path.GetFileName(f).ToLower(); if (!CrashFile(Plat.Os, n)) continue; DateTime w = File.GetLastWriteTime(f); if (w < started.AddMinutes(-1) || w > alive.AddMinutes(10)) continue; found.Add(f); } } catch (Exception) { } }
    r.AppendLine("== Unity crash files =="); if (found.Count == 0) r.AppendLine(NoFiles(Plat.Os));
    int k = 0; foreach (string f in found) { string copy = Path.Combine(dir, (k++) + "_" + Path.GetFileName(f)); Safe(() => File.Copy(f, copy, true)); r.AppendLine(f + " -> " + copy);
     if (Path.GetFileName(f).ToLower() == "error.log") { r.AppendLine("---- " + f + " ----"); r.AppendLine(Tail(f, 120)); } }
    File.WriteAllText(Path.Combine(dir, "RaceLab crash report.txt"), r.ToString());
    foreach (string n in new[] { "steps.log", "errors.log", "recent_log.txt", "session.txt" }) { string src = P(n); Safe(() => { if (File.Exists(src)) File.Copy(src, Path.Combine(dir, n), true); }); }
    Safe(() => File.Delete(P("session.txt")));
    // keep the last 10 reports
    List<string> all = new List<string>(Directory.GetDirectories(folder, "Crash *")); all.Sort(); while (all.Count > 10) { string old = all[0]; all.RemoveAt(0); Safe(() => Directory.Delete(old, true)); }
    pendingMessage = "The last session ended unexpectedly. RaceLab saved a crash report to:\n\n" + dir + "\n\nPlease send the whole folder to the mod author.";
    Debug.LogWarning("[RaceLab] last session ended unexpectedly; crash report: " + dir);
   } catch (Exception e) { Debug.LogWarning("[RaceLab] crash report failed: " + e.Message); } }
  // a crash file, by its name in lower case
  public static bool CrashFile(int os, string n) { return os == Plat.Mac ? n.StartsWith("cities") && (n.EndsWith(".crash") || n.EndsWith(".ips")) : n == "error.log" || n.EndsWith(".dmp") || n == "crash.json"; }
  static string NoFiles(int os) { return os == Plat.Linux ? "none found (on Linux the system may have kept a core dump: \"coredumpctl info\" in a terminal shows the last one)" : os == Plat.Mac ? "none found (macOS keeps them in ~/Library/Logs/DiagnosticReports; a freeze ended by force may leave none)" : "none found (Unity writes them only for some crashes; a freeze ended by force leaves none)"; }
  static string Tail(string path, int lines) { try { if (!File.Exists(path)) return "(none)"; string[] all = File.ReadAllLines(path); int s = Math.Max(0, all.Length - lines); return all.Length == 0 ? "(empty)" : string.Join(Environment.NewLine, all, s, all.Length - s); } catch (Exception e) { return "(unreadable: " + e.Message + ")"; } }
  static void ShowMessage() {
   try { if (UIView.GetAView() == null || UIView.library == null) return; string m = pendingMessage; pendingMessage = null;
    ExceptionPanel panel = UIView.library.ShowModal<ExceptionPanel>("ExceptionPanel"); if (panel != null) panel.SetMessage("RaceLab", m, false);
   } catch (Exception) { pendingMessage = null; } }
 }
}
