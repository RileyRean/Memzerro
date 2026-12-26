using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Forms = System.Windows.Forms;

namespace StandbyApp
{
    public partial class App : Application
    {
        // From Directory.Build.props.
        public static readonly string Name = Assembly.GetExecutingAssembly().GetName().Name;

        Mutex _one;
        EventWaitHandle _show;
        Forms.NotifyIcon _tray;
        MainWindow _window;
        Cleaner _cleaner;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            bool first;
            _one = new Mutex(true, "Local\\" + Name + ".One", out first);
            _show = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\" + Name + ".Show");
            // A second start opens the window of the first.
            if (!first) { _show.Set(); Shutdown(); return; }
            ThreadPool.RegisterWaitForSingleObject(_show, (s, t) => Dispatcher.BeginInvoke(new Action(ShowWindow)), null, -1, false);
            DispatcherUnhandledException += (s, a) => { Log.Warn("Error: " + a.Exception); a.Handled = true; };

            Log.Info(Name + " " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3) + " started");
            _cleaner = new Cleaner(AppSettings.Load());
            _cleaner.Start();
            Tray();
            if (!e.Args.Contains(Autostart.Argument)) ShowWindow();
        }

        void Tray()
        {
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("Open", null, (s, a) => ShowWindow());
            var clean = menu.Items.Add("Clean now");
            clean.Click += async (s, a) =>
            {
                clean.Enabled = false;
                try { await Task.Run(() => _cleaner.CleanNow("asked for in the tray menu")); }
                catch (Exception ex) { Log.Warn("Clean now: " + ex); }
                finally { clean.Enabled = true; }
            };
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("Exit", null, (s, a) => Shutdown());
            using (var icon = GetResourceStream(new Uri("pack://application:,,,/app.ico")).Stream)
                _tray = new Forms.NotifyIcon { Icon = new System.Drawing.Icon(icon, Forms.SystemInformation.SmallIconSize), Text = Name, ContextMenuStrip = menu, Visible = true };
            _tray.MouseClick += (s, a) => { if (a.Button == Forms.MouseButtons.Left) ShowWindow(); };
        }

        void ShowWindow()
        {
            if (_window == null)
            {
                _window = new MainWindow(_cleaner);
                _window.Closed += (s, a) => _window = null;
                _window.Show();
            }
            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
            _window.Activate();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_tray != null) _tray.Dispose();
            base.OnExit(e);
        }
    }
}
