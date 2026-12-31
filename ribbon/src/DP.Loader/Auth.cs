using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Identity.Client;
using Microsoft.Identity.Client.Broker;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace DP.Loader
{
    internal class AuthConfig
    {
        public string TenantId = "";
        public string ClientId = "";
        public string Domain = "designprocess.net.au";
        public bool Enforce = false;

        public bool IsConfigured
        {
            get { Guid g; return Guid.TryParse(TenantId, out g) && Guid.TryParse(ClientId, out g); }
        }

        // Four flat keys - not worth a JSON library dependency inside AutoCAD.
        public static AuthConfig Load(string path)
        {
            var cfg = new AuthConfig();
            try
            {
                string json = File.ReadAllText(path);
                cfg.TenantId = Str(json, "tenantId", cfg.TenantId);
                cfg.ClientId = Str(json, "clientId", cfg.ClientId);
                cfg.Domain = Str(json, "domain", cfg.Domain).TrimStart('@').ToLowerInvariant();
                cfg.Enforce = Regex.IsMatch(json, "\"enforce\"\\s*:\\s*true", RegexOptions.IgnoreCase);
            }
            catch (Exception ex) { Log.Write("dp.auth.json not read: " + ex.Message); }
            return cfg;
        }

        private static string Str(string json, string key, string fallback)
        {
            Match m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value.Trim() : fallback;
        }
    }

    internal class AuthOutcome
    {
        public bool Ok;
        public string Status = "";   // short machine-ish word for the report
        public string Message = "";  // what the user is told
        public string User = "";

        public static AuthOutcome Pending() { return new AuthOutcome { Status = "pending", Message = "Sign-in check has not finished." }; }
    }

    internal static class Auth
    {
        private static readonly string[] Scopes = { "User.Read" };

        /// Runs on a background thread. Must not touch the AutoCAD API.
        public static async Task<AuthOutcome> SignInAsync(AuthConfig cfg, IntPtr hwnd, bool interactive)
        {
            IPublicClientApplication app = PublicClientApplicationBuilder.Create(cfg.ClientId)
                .WithAuthority(AzureCloudInstance.AzurePublic, cfg.TenantId)   // single tenant: other organisations are refused by Microsoft
                .WithDefaultRedirectUri()
                .WithParentActivityOrWindow(() => hwnd)
                .WithBroker(new BrokerOptions(BrokerOptions.OperatingSystems.Windows) { Title = "Design Process CAD Tools" })
                .Build();

            AuthenticationResult result;
            try
            {
                var accounts = await app.GetAccountsAsync().ConfigureAwait(false);
                IAccount account = accounts.FirstOrDefault() ?? PublicClientApplication.OperatingSystemAccount;
                result = await app.AcquireTokenSilent(Scopes, account).ExecuteAsync().ConfigureAwait(false);
            }
            catch (MsalUiRequiredException ex)
            {
                if (!interactive)
                    return new AuthOutcome { Status = "sign-in-needed", Message = "Sign in needed. Type DPSIGNIN. (" + ex.ErrorCode + ")" };
                result = await app.AcquireTokenInteractive(Scopes).ExecuteAsync().ConfigureAwait(false);
            }

            string user = result.Account != null ? (result.Account.Username ?? "") : "";
            if (!string.Equals(result.TenantId, cfg.TenantId, StringComparison.OrdinalIgnoreCase))
                return new AuthOutcome { Status = "wrong-organisation", User = user, Message = user + " is not a Design Process account." };
            if (!user.ToLowerInvariant().EndsWith("@" + cfg.Domain))
                return new AuthOutcome { Status = "wrong-domain", User = user, Message = user + " is not an @" + cfg.Domain + " account." };

            return new AuthOutcome { Ok = true, Status = "signed-in", User = user, Message = "Signed in as " + user + "." };
        }
    }

    internal static class Gate
    {
        public static void Check(bool interactive)
        {
            AuthConfig cfg = State.Config;
            if (!cfg.IsConfigured)
            {
                State.Auth = new AuthOutcome { Status = "not-configured", Message = "Sign-in is not set up yet (dp.auth.json has no tenant / client ID)." };
                Apply();
                return;
            }
            IntPtr hwnd = State.MainHwnd;
            Task.Run(async () =>
            {
                AuthOutcome outcome;
                try { outcome = await Auth.SignInAsync(cfg, hwnd, interactive).ConfigureAwait(false); }
                catch (MsalServiceException ex) { outcome = new AuthOutcome { Status = "refused:" + ex.ErrorCode, Message = "Microsoft refused the sign-in: " + ex.Message }; }
                catch (MsalClientException ex) { outcome = new AuthOutcome { Status = "client:" + ex.ErrorCode, Message = "Sign-in did not complete: " + ex.Message }; }
                catch (Exception ex) { outcome = new AuthOutcome { Status = "error:" + ex.GetType().Name, Message = "Sign-in failed: " + ex.Message }; Log.Write(ex.ToString()); }
                Ui.Post(() => { State.Auth = outcome; Apply(); });
            });
        }

        private static void Apply()
        {
            Log.Say("DP: " + State.Auth.Message + (State.Unlocked ? (State.Config.Enforce ? "" : " Not enforced yet - tools loaded anyway.") : " Tools are locked."));
            Tools.EnsureLoaded(AcApp.DocumentManager.MdiActiveDocument);
            RibbonSpike.Build();
        }
    }
}
