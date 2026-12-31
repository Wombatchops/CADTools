using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.Windows;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace DP.Loader
{
    /// Minimal runtime ribbon tab: proves it appears in each product and survives a workspace change.
    internal static class RibbonSpike
    {
        private const string TabId = "DP_SPIKE_TAB";
        private static bool _hooked;

        public static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            // Workspace switches throw runtime tabs away - rebuild after each one.
            AcApp.SystemVariableChanged += (s, e) => { if (e.Name == "WSCURRENT") Ui.Post(Build); };
            if (ComponentManager.Ribbon == null) ComponentManager.ItemInitialized += OnItemInitialized;
            else Build();
        }

        private static void OnItemInitialized(object sender, RibbonItemEventArgs e)
        {
            if (ComponentManager.Ribbon == null) return;
            ComponentManager.ItemInitialized -= OnItemInitialized;
            Ui.Post(Build);
        }

        public static void Build()
        {
            try
            {
                RibbonControl ribbon = ComponentManager.Ribbon;
                if (ribbon == null) return;
                RibbonTab old = ribbon.FindTab(TabId);
                if (old != null) ribbon.Tabs.Remove(old);

                bool on = State.Unlocked;
                var tab = new RibbonTab { Title = "Design Process", Id = TabId };

                var tools = new RibbonPanelSource { Title = on ? "Spike" : "Spike (locked)" };
                tools.Items.Add(Button("DP Hello", "DPHELLO", on));
                tools.Items.Add(Button("Seal Test", "DPSEALTEST", on));
                tab.Panels.Add(new RibbonPanel { Source = tools });

                var dp = new RibbonPanelSource { Title = "Design Process" };
                dp.Items.Add(Button(State.Auth.Ok ? "Signed in" : "Sign in", "DPSIGNIN", true));
                dp.Items.Add(Button("Spike Report", "DPSPIKE", true));
                tab.Panels.Add(new RibbonPanel { Source = dp });

                ribbon.Tabs.Add(tab);
            }
            catch (Exception ex) { Log.Write("Ribbon build failed: " + ex); }
        }

        private static RibbonButton Button(string text, string command, bool enabled)
        {
            return new RibbonButton
            {
                Text = text, ShowText = true, Size = RibbonItemSize.Standard,
                CommandParameter = command, CommandHandler = new SendCommand(), IsEnabled = enabled
            };
        }

        private class SendCommand : System.Windows.Input.ICommand
        {
            public event EventHandler CanExecuteChanged { add { } remove { } }
            public bool CanExecute(object parameter) { return true; }
            public void Execute(object parameter)
            {
                var button = parameter as RibbonButton;
                Document doc = AcApp.DocumentManager.MdiActiveDocument;
                if (button == null || doc == null) return;
                doc.SendStringToExecute("\x1B\x1B" + button.CommandParameter + " ", true, false, true);
            }
        }
    }
}
