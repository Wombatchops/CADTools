// DPRibbonSetup.exe - one file, double-click to install or update the Design Process ribbon
// for the current Windows user. No admin rights.
//   (no switches)  install / update, then report any existing AutoCAD customisation found
//   /quiet         no windows; exit code 0 = ok
//   /uninstall     remove the ribbon
//   /scan          only write the report of existing AutoCAD customisation; change nothing
//   /clean         after installing, back up and remove the items in the report (asks first)
//   /profile       AutoCAD switches to a clean "DP - <name>" copy of its profile at every start
//   /noprofile     turn that off again (or type DPPROFILEUNDO in AutoCAD)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DP.Setup
{
    internal static class Program
    {
        private const string Title = "Design Process CAD Tools";
        private static readonly string AppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        private static readonly string Plugins = Path.Combine(AppData, "Autodesk", "ApplicationPlugins");
        private static readonly string Target = Path.Combine(Plugins, "DesignProcess.bundle");
        private static readonly string DataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DesignProcess", "CADTools");
        private static bool _quiet;

        [STAThread]
        private static int Main(string[] args)
        {
            var sw = new HashSet<string>(args.Select(a => a.TrimStart('/', '-').ToLowerInvariant()));
            _quiet = sw.Contains("quiet");
            string version = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            try
            {
                if (sw.Contains("scan"))
                {
                    string report = WriteReport(Customisation.Scan());
                    Tell("Nothing was changed. Report saved to:\n" + report, false);
                    return 0;
                }
                if (Process.GetProcessesByName("acad").Length > 0)
                {
                    Tell("AutoCAD is running. Close every AutoCAD window, then run this again.", true);
                    return 2;
                }
                if (sw.Contains("uninstall"))
                {
                    if (Directory.Exists(Target)) Directory.Delete(Target, true);
                    Tell("Design Process ribbon removed.", false);
                    return 0;
                }

                Install();
                string marker = Path.Combine(AppData, "DesignProcess", "CADTools", "profile.auto");
                if (sw.Contains("profile")) { Directory.CreateDirectory(Path.GetDirectoryName(marker)); File.WriteAllText(marker, "Created by DPRibbonSetup /profile. Delete this file to stop AutoCAD switching to the DP profile."); }
                if (sw.Contains("noprofile") && File.Exists(marker)) File.Delete(marker);
                List<Finding> found = Customisation.Scan();
                string reportPath = WriteReport(found);
                string msg = "Design Process ribbon v" + version + " installed.\nStart AutoCAD and type DPSPIKE.";

                if (found.Count > 0 && sw.Contains("clean"))
                {
                    string list = string.Join("\n", found.Take(18).Select(f => "  " + f.Kind + ": " + f.Label));
                    if (found.Count > 18) list += "\n  ... and " + (found.Count - 18) + " more (see report)";
                    bool go = _quiet || MessageBox.Show(
                        "These existing AutoCAD customisations will be backed up and then removed:\n\n" + list +
                        "\n\nFull list: " + reportPath + "\n\nContinue?", Title,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
                    if (go)
                    {
                        string backup = Customisation.Clean(found);
                        msg += "\n\n" + found.Count + " existing item(s) backed up to:\n" + backup;
                    }
                    else msg += "\n\nExisting customisation was left alone.";
                }
                else if (found.Count > 0)
                {
                    msg += "\n\n" + found.Count + " existing AutoCAD customisation item(s) were found and left alone.\nReport: " + reportPath;
                }
                if (File.Exists(marker)) msg += "\n\nClean DP profile: ON. AutoCAD will switch to a \"DP - ...\" copy of its profile when it starts.";
                Tell(msg, false);
                return 0;
            }
            catch (Exception ex)
            {
                Tell("Setup did not finish:\n" + ex.Message, true);
                return 1;
            }
        }

        private static void Install()
        {
            string staging = Target + ".new";
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            Directory.CreateDirectory(staging);
            string root = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;

            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("bundle.zip"))
            using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry e in zip.Entries)
                {
                    string dest = Path.GetFullPath(Path.Combine(staging, e.FullName));
                    if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Bad path in package: " + e.FullName);
                    if (e.FullName.EndsWith("/")) { Directory.CreateDirectory(dest); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    using (Stream src = e.Open())
                    using (FileStream dst = File.Create(dest)) src.CopyTo(dst);
                }
            }
            // Keep a tenant / client ID that was already filled in on this PC.
            foreach (string old in Directory.Exists(Target) ? Directory.GetFiles(Target, "dp.auth.json", SearchOption.AllDirectories) : new string[0])
            {
                string rel = old.Substring(Target.Length).TrimStart('\\');
                string neu = Path.Combine(staging, rel);
                if (File.Exists(neu) && !File.ReadAllText(old).Contains("PUT-")) File.Copy(old, neu, true);
            }
            if (Directory.Exists(Target)) Directory.Delete(Target, true);
            Directory.Move(staging, Target);
        }

        private static string WriteReport(List<Finding> found)
        {
            Directory.CreateDirectory(DataDir);
            string path = Path.Combine(DataDir, "ExistingCustomisation_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
            var sb = new StringBuilder();
            sb.AppendLine("Existing AutoCAD customisation found for " + Environment.UserName + " on " + Environment.MachineName);
            sb.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "   items: " + found.Count);
            sb.AppendLine();
            foreach (Finding f in found) sb.AppendLine(f.Kind.PadRight(16) + f.Label + (f.Detail == "" ? "" : "   [" + f.Detail + "]"));
            sb.AppendLine();
            sb.AppendLine("Reported only, never changed by /clean: main and partial CUIx menus, support and trusted paths, plug-ins under ProgramData.");
            foreach (string s in Customisation.ReportOnly()) sb.AppendLine("  " + s);
            File.WriteAllText(path, sb.ToString());
            return path;
        }

        private static void Tell(string text, bool error)
        {
            if (_quiet) { Console.WriteLine(text); return; }
            MessageBox.Show(text, Title, MessageBoxButtons.OK, error ? MessageBoxIcon.Error : MessageBoxIcon.Information);
        }
    }

    internal class Finding
    {
        public string Kind = "", Label = "", Detail = "";
        public string Path = "";          // file or folder to move
        public string RegKey = "";        // HKCU sub-key to export and delete
    }

    /// Finds, and on request backs up then removes, per-user AutoCAD start-up customisation.
    /// Registry and folder locations are from memory of how AutoCAD stores them - confirm on a real PC
    /// with /scan before using /clean.
    internal static class Customisation
    {
        private static readonly string AppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        private const string AcadKey = @"Software\Autodesk\AutoCAD";

        public static List<Finding> Scan()
        {
            var list = new List<Finding>();

            // 1. User start-up LISP. acad20xx.lsp / acad20xxdoc.lsp belong to Autodesk and are not touched.
            string adsk = Path.Combine(AppData, "Autodesk");
            if (Directory.Exists(adsk))
                foreach (string name in new[] { "acad.lsp", "acaddoc.lsp", "acad.rx" })
                    foreach (string f in SafeFiles(adsk, name))
                        list.Add(new Finding { Kind = "Start-up file", Label = f, Path = f });

            // 2. Other people's plug-in bundles in this user's ApplicationPlugins folder.
            string plugins = Path.Combine(adsk, "ApplicationPlugins");
            if (Directory.Exists(plugins))
                foreach (string d in Directory.GetDirectories(plugins))
                    if (!Path.GetFileName(d).StartsWith("DesignProcess.bundle", StringComparison.OrdinalIgnoreCase))
                        list.Add(new Finding { Kind = "Plug-in bundle", Label = d, Path = d });

            // 3. APPLOAD Startup Suite, per release / product / profile.
            foreach (string profile in ProfileKeys())
            {
                string key = profile + @"\Dialogs\Appload\Startup";
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(key))
                {
                    if (k == null) continue;
                    var files = k.GetValueNames().Where(n => n.EndsWith("Startup", StringComparison.OrdinalIgnoreCase) && !n.StartsWith("Num", StringComparison.OrdinalIgnoreCase))
                                 .Select(n => Convert.ToString(k.GetValue(n))).Where(v => v != "").ToList();
                    if (files.Count > 0)
                        list.Add(new Finding { Kind = "Startup Suite", Label = @"HKCU\" + key, Detail = string.Join("; ", files), RegKey = key });
                }
            }
            return list;
        }

        public static List<string> ReportOnly()
        {
            var lines = new List<string>();
            foreach (string profile in ProfileKeys())
            {
                using (RegistryKey g = Registry.CurrentUser.OpenSubKey(profile + @"\General Configuration"))
                    if (g != null)
                        foreach (string v in new[] { "MenuFile", "EnterpriseMenuFile" })
                            if (Convert.ToString(g.GetValue(v, "")) != "") lines.Add(v + " = " + g.GetValue(v) + "   (" + profile + ")");
                using (RegistryKey g = Registry.CurrentUser.OpenSubKey(profile + @"\General"))
                    if (g != null && Convert.ToString(g.GetValue("ACAD", "")) != "") lines.Add("Support paths = " + g.GetValue("ACAD") + "   (" + profile + ")");
            }
            string pd = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Autodesk", "ApplicationPlugins");
            if (Directory.Exists(pd)) foreach (string d in Directory.GetDirectories(pd)) lines.Add("All-users plug-in = " + d);
            return lines;
        }

        /// Moves files / folders and exports then deletes registry keys. Returns the backup folder.
        public static string Clean(List<Finding> found)
        {
            string backup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DesignProcess", "CADTools", "backup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(backup);
            var log = new StringBuilder("Backed up and removed. To undo: move each item back to its original path; double-click the .reg files.\r\n\r\n");
            int n = 0;
            foreach (Finding f in found)
            {
                n++;
                if (f.Path != "")
                {
                    string dest = Path.Combine(backup, n.ToString("000") + "_" + Path.GetFileName(f.Path));
                    if (Directory.Exists(f.Path)) Directory.Move(f.Path, dest); else if (File.Exists(f.Path)) File.Move(f.Path, dest); else continue;
                    log.AppendLine(dest + "   <-   " + f.Path);
                }
                else if (f.RegKey != "")
                {
                    string reg = Path.Combine(backup, n.ToString("000") + "_StartupSuite.reg");
                    var p = Process.Start(new ProcessStartInfo("reg.exe", "export \"HKCU\\" + f.RegKey + "\" \"" + reg + "\" /y") { CreateNoWindow = true, UseShellExecute = false });
                    p.WaitForExit();
                    if (p.ExitCode != 0 || !File.Exists(reg)) throw new IOException("Could not back up " + f.RegKey + " - nothing was removed from it.");
                    Registry.CurrentUser.DeleteSubKeyTree(f.RegKey, false);
                    log.AppendLine(reg + "   <-   HKCU\\" + f.RegKey);
                }
            }
            File.WriteAllText(Path.Combine(backup, "README.txt"), log.ToString());
            return backup;
        }

        private static IEnumerable<string> ProfileKeys()
        {
            using (RegistryKey acad = Registry.CurrentUser.OpenSubKey(AcadKey))
            {
                if (acad == null) yield break;
                foreach (string rel in acad.GetSubKeyNames().Where(n => n.StartsWith("R")))
                    using (RegistryKey r = acad.OpenSubKey(rel))
                        foreach (string prod in r.GetSubKeyNames().Where(n => n.StartsWith("ACAD-")))
                            using (RegistryKey profiles = r.OpenSubKey(prod + @"\Profiles"))
                            {
                                if (profiles == null) continue;
                                foreach (string p in profiles.GetSubKeyNames())
                                    yield return AcadKey + "\\" + rel + "\\" + prod + @"\Profiles\" + p;
                            }
            }
        }

        private static IEnumerable<string> SafeFiles(string root, string pattern)
        {
            try { return Directory.GetFiles(root, pattern, SearchOption.AllDirectories); }
            catch { return new string[0]; }
        }
    }
}
