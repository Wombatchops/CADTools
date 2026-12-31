using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Registry = Microsoft.Win32.Registry;
using RegistryKey = Microsoft.Win32.RegistryKey;

namespace DP.Loader
{
    /// A clean Design Process copy of whatever AutoCAD profile is in use.
    /// The original profile is never edited: we copy it to "DP - <name>", switch to the copy and
    /// strip the copy. Each product keeps its own twin, because the verticals start with their own
    /// profile (their shortcuts pass /p) and that profile carries settings the vertical needs.
    internal static class DpProfile
    {
        public const string Prefix = "DP - ";
        private static readonly string Marker = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesignProcess", "CADTools", "profile.auto");
        private static readonly string PreviousFile = Path.Combine(Log.Folder, "previousProfile.txt");

        /// Set by DPRibbonSetup.exe /profile - switch to the DP twin at every start without asking.
        public static bool Auto { get { return File.Exists(Marker); } }

        public static void Apply(bool restrip)
        {
            try
            {
                dynamic prefs = AcApp.Preferences;
                dynamic profiles = prefs.Profiles;
                string current = Convert.ToString(profiles.ActiveProfile);
                if (current.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
                {
                    if (restrip) Strip(prefs, current); else Log.Write("Profile already " + current);
                    return;
                }

                string twin = Prefix + current;
                bool isNew = !Exists(twin);
                if (isNew) profiles.CopyProfile(current, twin);
                Directory.CreateDirectory(Log.Folder);
                File.WriteAllText(PreviousFile, current);
                profiles.ActiveProfile = twin;
                Log.Say("DP: profile \"" + twin + "\" " + (isNew ? "created from" : "selected in place of") + " \"" + current + "\". The original is unchanged. DPPROFILEUNDO switches back.");
                if (isNew || restrip) Strip(prefs, twin);
            }
            catch (Exception ex) { Log.Say("DP: profile step failed - nothing else was changed. " + ex.Message); Log.Write(ex.ToString()); }
        }

        public static void Undo()
        {
            try
            {
                if (!File.Exists(PreviousFile)) { Log.Say("DP: no earlier profile recorded."); return; }
                string previous = File.ReadAllText(PreviousFile).Trim();
                dynamic profiles = ((dynamic)AcApp.Preferences).Profiles;
                profiles.ActiveProfile = previous;
                if (File.Exists(Marker)) File.Delete(Marker);
                Log.Say("DP: back on profile \"" + previous + "\". The DP profile was kept; delete it in Options > Profiles if not wanted.");
            }
            catch (Exception ex) { Log.Say("DP: could not switch back. Use Options > Profiles. " + ex.Message); }
        }

        /// Removes from the ACTIVE (DP) profile: support and trusted paths outside Autodesk / Design Process
        /// folders, the enterprise menu, and the APPLOAD Startup Suite. The main CUIx is left alone.
        private static void Strip(dynamic prefs, string name)
        {
            var removed = new List<string>();
            dynamic files = prefs.Files;

            string support = Convert.ToString(files.SupportPath);
            string keptSupport = Filter(support, removed, "Support path");
            if (keptSupport != support) files.SupportPath = keptSupport;

            try
            {
                string trusted = Convert.ToString(AcApp.GetSystemVariable("TRUSTEDPATHS"));
                string keptTrusted = Filter(trusted, removed, "Trusted path");
                if (keptTrusted != trusted) AcApp.SetSystemVariable("TRUSTEDPATHS", keptTrusted);
            }
            catch (Exception ex) { Log.Write("TRUSTEDPATHS not changed: " + ex.Message); }

            try
            {
                string ent = Convert.ToString(files.EnterpriseMenuFile);
                if (ent != "" && ent != ".") { files.EnterpriseMenuFile = "."; removed.Add("Enterprise menu: " + ent); }
            }
            catch (Exception ex) { Log.Write("Enterprise menu not changed: " + ex.Message); }

            try
            {
                string key = HostApplicationServices.Current.UserRegistryProductRootKey + @"\Profiles\" + name + @"\Dialogs\Appload\Startup";
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key, true))
                    if (k != null)
                        foreach (string v in k.GetValueNames())
                        {
                            if (!v.StartsWith("Num", StringComparison.OrdinalIgnoreCase) && v != "") removed.Add("Startup Suite: " + k.GetValue(v));
                            if (v != "") k.DeleteValue(v, false);
                        }
            }
            catch (Exception ex) { Log.Write("Startup Suite not changed: " + ex.Message); }

            string report = Path.Combine(Log.Folder, "ProfileStrip_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
            File.WriteAllLines(report, new[] { "Removed from profile \"" + name + "\" (the original profile still has all of these):", "" }.Concat(removed));
            Log.Say("DP: " + removed.Count + " item(s) stripped from the DP profile. List: " + report + (removed.Count > 0 ? "  Restart AutoCAD to finish." : ""));
        }

        private static string Filter(string list, List<string> removed, string kind)
        {
            var keep = new List<string>();
            foreach (string raw in (list ?? "").Split(';'))
            {
                string p = raw.Trim();
                if (p == "") continue;
                if (IsStandard(p)) keep.Add(p); else removed.Add(kind + ": " + p);
            }
            return string.Join(";", keep);
        }

        /// Standard = inside an Autodesk or Design Process folder. Everything else is somebody's customisation.
        private static bool IsStandard(string path)
        {
            string p = Environment.ExpandEnvironmentVariables(path).Replace('/', '\\').TrimEnd('\\', '.').ToLowerInvariant();
            if (p.Contains("\\autodesk\\") || p.EndsWith("\\autodesk") || p.Contains("\\designprocess\\")) return true;
            try
            {
                string install = Path.GetDirectoryName(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName).ToLowerInvariant();
                return p.StartsWith(install);
            }
            catch { return false; }
        }

        private static bool Exists(string name)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(HostApplicationServices.Current.UserRegistryProductRootKey + @"\Profiles\" + name))
                return k != null;
        }
    }
}
