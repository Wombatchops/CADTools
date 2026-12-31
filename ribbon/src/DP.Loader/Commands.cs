using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Registry = Microsoft.Win32.Registry;
using RegistryKey = Microsoft.Win32.RegistryKey;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace DP.Loader
{
    public class Commands
    {
        /// DPSPIKE - prints everything the spike needs recorded. Copy the output into the results sheet.
        [CommandMethod("DPSPIKE")]
        public void Report()
        {
            Editor ed = AcApp.DocumentManager.MdiActiveDocument.Editor;
            var lines = new List<string>();
            lines.Add("---- DP spike report ----");
            lines.Add("Loader          : " + State.Version + "  (" + State.Dir + ")");
            lines.Add(".NET runtime    : " + RuntimeInformation.FrameworkDescription);
            lines.Add("Product (reg)   : " + Product.RegistryName());
            lines.Add("Product (guess) : " + Product.Guess());
            lines.Add("ACADVER         : " + Var("ACADVER") + "   PRODUCT: " + Var("PRODUCT") + "   PROGRAM: " + Var("PROGRAM"));
            lines.Add("COLORTHEME      : " + Var("COLORTHEME") + "  (0 dark, 1 light)");
            lines.Add("WSCURRENT       : " + Var("WSCURRENT") + "   Profile: " + Var("CPROFILE") + "   DP profile auto: " + DpProfile.Auto);
            lines.Add("Windows user    : " + Environment.UserDomainName + "\\" + Environment.UserName + "   LOGINNAME: " + Var("LOGINNAME"));
            lines.Add("Autodesk ID     : ONLINEUSERID=" + Var("ONLINEUSERID") + "   ONLINEUSERNAME=" + Var("ONLINEUSERNAME"));
            lines.Add("Microsoft       : " + State.Auth.Status + "  " + State.Auth.User);
            lines.Add("                  " + State.Auth.Message);
            lines.Add("Enforce sign-in : " + State.Config.Enforce + "   Tools unlocked: " + State.Unlocked);
            lines.Add("Log             : " + Path.Combine(Log.Folder, "logs", "loader.log"));
            lines.Add("-------------------------");
            foreach (string l in lines) { ed.WriteMessage("\n" + l); Log.Write(l); }
        }

        /// DPPROFILE - copy the current profile to "DP - <name>", switch to it and strip the copy.
        [CommandMethod("DPPROFILE")]
        public void Profile() { DpProfile.Apply(true); }

        /// DPPROFILEUNDO - go back to the profile that was in use before.
        [CommandMethod("DPPROFILEUNDO")]
        public void ProfileUndo() { DpProfile.Undo(); }

        /// DPSIGNIN - Microsoft sign-in with a prompt if Windows cannot do it silently.
        [CommandMethod("DPSIGNIN")]
        public void SignIn()
        {
            Log.Say("DP: checking Microsoft sign-in...");
            Gate.Check(true);
        }

        /// DPSEALTEST - Level 2 proof: encrypt a LISP routine to this Windows user, read it back,
        /// decrypt in memory and load it without a readable file on disk. Then type DPSEALED.
        [CommandMethod("DPSEALTEST")]
        public void SealTest()
        {
            if (!State.Unlocked) { Log.Say("DP: locked - sign in first (DPSIGNIN)."); return; }
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            const string lisp = "(defun c:DPSEALED () (princ \"\\nDP spike: sealed LISP decrypted in memory and loaded - OK.\") (princ))";
            byte[] entropy = Encoding.UTF8.GetBytes("DP.CADTools.spike");

            string file = Path.Combine(Log.Folder, "cache", "spike.sealed");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, ProtectedData.Protect(Encoding.UTF8.GetBytes(lisp), entropy, DataProtectionScope.CurrentUser));

            string back = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file), entropy, DataProtectionScope.CurrentUser));
            doc.SendStringToExecute(back + " ", true, false, false);
            Log.Say("DP: sealed file written to " + file + " (" + new FileInfo(file).Length + " bytes, unreadable outside this Windows account). Now type DPSEALED.");
        }

        internal static string Var(string name)
        {
            try { object v = AcApp.GetSystemVariable(name); return v == null ? "(null)" : "\"" + v + "\""; }
            catch { return "(not available)"; }
        }
    }

    internal static class Product
    {
        public static string RegistryName()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(HostApplicationServices.Current.MachineRegistryProductRootKey))
                    return key == null ? "(key not found)" : Convert.ToString(key.GetValue("ProductName", "(no ProductName)"));
            }
            catch (System.Exception ex) { return "(error: " + ex.Message + ")"; }
        }

        /// Best guess from the modules each vertical loads. The marker names are from memory and
        /// are exactly what the spike is meant to confirm - the matched markers are printed.
        public static string Guess()
        {
            var found = new List<string>();
            try
            {
                foreach (System.Diagnostics.ProcessModule m in System.Diagnostics.Process.GetCurrentProcess().Modules)
                {
                    string n = m.ModuleName.ToLowerInvariant();
                    if (n.StartsWith("aeccdb") || n.StartsWith("aeccui")) Add(found, "Civil 3D");
                    else if (n.StartsWith("pnp3d") || n.StartsWith("pnpproject")) Add(found, "Plant 3D");
                    else if (n.StartsWith("astmodel") || n.StartsWith("asmgd") || n.StartsWith("astcontrols")) Add(found, "Advance Steel");
                    else if (n.StartsWith("aecb")) Add(found, "MEP");
                }
            }
            catch (System.Exception ex) { return "(error: " + ex.Message + ")"; }
            return found.Count == 0 ? "AutoCAD (no vertical markers found)" : string.Join(" + ", found);
        }

        private static void Add(List<string> list, string s) { if (!list.Contains(s)) list.Add(s); }
    }
}
