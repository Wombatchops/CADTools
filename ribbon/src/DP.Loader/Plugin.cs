// DP ribbon - Phase 0 spike. Proves: Autoloader in each product, Microsoft sign-in from
// inside AutoCAD, runtime ribbon tab, gated LISP load, DPAPI-sealed LISP loaded from memory,
// and what AutoCAD reports about the signed-in Autodesk account. Not production code.
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: ExtensionApplication(typeof(DP.Loader.Plugin))]
[assembly: CommandClass(typeof(DP.Loader.Commands))]

namespace DP.Loader
{
    internal static class State
    {
        public static AuthConfig Config = new AuthConfig();
        public static AuthOutcome Auth = AuthOutcome.Pending();
        public static IntPtr MainHwnd = IntPtr.Zero;
        public static string Version = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
        public static string Dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

        /// Tools run when sign-in passed, or when the config says not to enforce yet (spike default).
        public static bool Unlocked { get { return Auth.Ok || !Config.Enforce; } }
    }

    public class Plugin : IExtensionApplication
    {
        public void Initialize()
        {
            try
            {
                AppDomain.CurrentDomain.AssemblyResolve += ResolveFromPluginFolder;
                Ui.Start();
                Ui.Post(Startup);
            }
            catch (System.Exception ex) { Log.Write("Initialize failed: " + ex); }
        }

        public void Terminate() { }

        private static void Startup()
        {
            try { State.MainHwnd = AcApp.MainWindow.Handle; } catch { }
            // One per-user copy wins, so the IDs are typed once and survive updates.
            string userCfg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesignProcess", "CADTools", "dp.auth.json");
            State.Config = AuthConfig.Load(File.Exists(userCfg) ? userCfg : Path.Combine(State.Dir, "dp.auth.json"));
            Log.Write("Loader " + State.Version + " started from " + State.Dir + " on " + RuntimeInformation.FrameworkDescription);
            if (DpProfile.Auto) DpProfile.Apply(false);
            RibbonSpike.Hook();
            AcApp.DocumentManager.DocumentActivated += (s, e) => Tools.EnsureLoaded(e.Document);
            Gate.Check(false);
        }

        // AutoCAD loads this DLL with LoadFrom; this is a fallback so MSAL and friends are
        // found beside it even if another add-in has changed the probing rules.
        private static Assembly ResolveFromPluginFolder(object sender, ResolveEventArgs args)
        {
            try
            {
                string file = Path.Combine(State.Dir, new AssemblyName(args.Name).Name + ".dll");
                return File.Exists(file) ? Assembly.LoadFrom(file) : null;
            }
            catch { return null; }
        }
    }

    /// Runs work on AutoCAD's main thread. Background tasks must never touch the AutoCAD API.
    internal static class Ui
    {
        private static readonly ConcurrentQueue<Action> Queue = new ConcurrentQueue<Action>();
        private static bool _hooked;

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr w, IntPtr l);

        public static void Start()
        {
            if (_hooked) return;
            AcApp.Idle += OnIdle;
            _hooked = true;
        }

        public static void Post(Action action)
        {
            Queue.Enqueue(action);
            // Wake the message loop so Idle fires even if the user is not touching AutoCAD.
            if (State.MainHwnd != IntPtr.Zero) PostMessage(State.MainHwnd, 0, IntPtr.Zero, IntPtr.Zero);
        }

        private static void OnIdle(object sender, EventArgs e)
        {
            Action action;
            while (Queue.TryDequeue(out action))
            {
                try { action(); }
                catch (System.Exception ex) { Log.Write("UI action failed: " + ex); }
            }
        }
    }

    internal static class Log
    {
        private static readonly object Gate = new object();
        public static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DesignProcess", "CADTools");

        public static void Write(string line)
        {
            try
            {
                lock (Gate)
                {
                    string dir = Path.Combine(Folder, "logs");
                    Directory.CreateDirectory(dir);
                    File.AppendAllText(Path.Combine(dir, "loader.log"),
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + line + Environment.NewLine);
                }
            }
            catch { }
        }

        /// Command line + log. Main thread only.
        public static void Say(string line)
        {
            Write(line);
            try
            {
                Document doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc != null) doc.Editor.WriteMessage("\n" + line);
            }
            catch { }
        }
    }

    /// Loads the company LISP into a drawing, once, and only when unlocked.
    internal static class Tools
    {
        private const string Flag = "DP.Loaded";

        public static void EnsureLoaded(Document doc)
        {
            try
            {
                if (doc == null || !State.Unlocked || doc.UserData.ContainsKey(Flag)) return;
                string lisp = Path.GetFullPath(Path.Combine(State.Dir, "..", "lisp", "dp_spike.lsp"));
                if (!File.Exists(lisp)) { Log.Say("DP: company LISP not found at " + lisp); return; }
                doc.UserData[Flag] = true;
                doc.SendStringToExecute("(load \"" + lisp.Replace('\\', '/') + "\" nil) ", true, false, false);
            }
            catch (System.Exception ex) { Log.Write("EnsureLoaded failed: " + ex); }
        }
    }
}
