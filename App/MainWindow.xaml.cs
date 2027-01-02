using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using StandbyCore;

namespace StandbyApp
{
    // Closing it only hides the app in the tray.
    public partial class MainWindow : Window
    {
        const int Shown = 15;
        static readonly Brush Fill = Colour(0x7C8694), Muted = Colour(0xB2B9C3), Calm = Colour(0x3FAE86), Playing = Colour(0xE0912A);
        readonly Cleaner _c;
        readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        bool _reading;

        public MainWindow(Cleaner c)
        {
            _c = c;
            InitializeComponent();
            Title = Wordmark.Text = App.Name;
            StateChanged += (s, a) => MaxState();
            MaxState();
            ((RadioButton)Nav.Children[0]).IsChecked = true;
            foreach (ScrollViewer page in Pages.Children) page.PreviewMouseWheel += Wheel;
            Fields();
            string problem = Autostart.Problem();
            WithWindows.IsEnabled = problem == null;
            AppNote.Text = string.Join(" ", new[] { problem, DataFolder.Problem, "Closing this window keeps " + App.Name + " in the tray; Exit is in the menu of its icon." + (Log.FilePath == null ? "" : " Log: " + Log.FilePath) }.Where(x => x != null));
            _timer.Tick += async (s, a) => { if (WindowState != WindowState.Minimized) await Read(); };
            _timer.Start();
            Loaded += async (s, a) => { await Read(); if (problem == null) WithWindows.IsChecked = await Task.Run(() => Autostart.IsOn()); };
            // A text box that still has the focus.
            Closing += (s, a) => Save();
            Closed += (s, a) => _timer.Stop();
        }

        static Brush Colour(int rgb)
        {
            var b = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
            b.Freeze();
            return b;
        }

        // ---------- the frame ----------

        // The pages are in the order of the list on the left.
        void Go(object sender, RoutedEventArgs a)
        {
            int at = Nav.Children.IndexOf((UIElement)sender);
            for (int i = 0; i < Pages.Children.Count; i++) Pages.Children[i].Visibility = i == at ? Visibility.Visible : Visibility.Collapsed;
        }

        // The page also scrolls over a text box, unless that box can still scroll itself in that direction.
        static void Wheel(object sender, MouseWheelEventArgs a)
        {
            var page = (ScrollViewer)sender;
            for (var d = a.OriginalSource as DependencyObject; d != null && d != page; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            {
                var inner = d as ScrollViewer;
                if (inner != null && (a.Delta > 0 ? inner.VerticalOffset > 0 : inner.VerticalOffset < inner.ScrollableHeight)) return;
            }
            page.ScrollToVerticalOffset(page.VerticalOffset - a.Delta);
            a.Handled = true;
        }

        // Windows lets a maximised window without its own frame reach over the edges of the screen.
        void MaxState()
        {
            bool max = WindowState == WindowState.Maximized;
            Root.Margin = max ? SystemParameters.WindowResizeBorderThickness : new Thickness(0);
            MaxButton.Tag = Geometry.Parse(max ? "M0,2 H8 V10 H0 Z M2,2 V0 H10 V8 H8" : "M0,0 H10 V10 H0 Z");
            MaxButton.ToolTip = max ? "Restore" : "Maximize";
        }

        void Minimize(object sender, RoutedEventArgs a) { WindowState = WindowState.Minimized; }
        void Maximize(object sender, RoutedEventArgs a) { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }
        void CloseWindow(object sender, RoutedEventArgs a) { Close(); }

        // ---------- settings ----------

        void Fields()
        {
            var s = _c.Settings;
            AfterGame.IsChecked = s.StandbyClosedGame; Idle.IsChecked = s.StandbyIdle; InGame.IsChecked = s.StandbyInGame; WindowsToo.IsChecked = s.StandbyWindowsToo;
            AfterMinutes.Text = Num(s.StandbyAfterGameMinutes); IdleMinutes.Text = Num(s.StandbyIdleMinutes); WindowsMinutes.Text = Num(s.StandbyWindowsMinutes);
            Least.Text = Num(s.StandbyLeastMb); Below.Text = Num(s.StandbyFreeBelowMb);
            Folders.Text = string.Join(Environment.NewLine, s.GameFolders);
            Names.Text = string.Join(Environment.NewLine, s.GameNames);
            IgnoredNames.Text = string.Join(Environment.NewLine, s.IgnoredNames);
        }

        static string Num(int v) { return v.ToString(CultureInfo.InvariantCulture); }

        // An unreadable number keeps the value in use.
        static int Parse(TextBox t, int old)
        {
            int v;
            return int.TryParse(t.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : old;
        }

        void Changed(object sender, RoutedEventArgs a) { Save(); }
        void Enter(object sender, KeyEventArgs a) { if (a.Key == Key.Enter) { Save(); a.Handled = true; } }

        void Save()
        {
            var old = _c.Settings;
            // A new object: the timer may be reading the old one.
            var s = new AppSettings
            {
                StandbyClosedGame = AfterGame.IsChecked == true, StandbyIdle = Idle.IsChecked == true, StandbyInGame = InGame.IsChecked == true,
                StandbyAfterGameMinutes = Parse(AfterMinutes, old.StandbyAfterGameMinutes), StandbyIdleMinutes = Parse(IdleMinutes, old.StandbyIdleMinutes),
                StandbyLeastMb = Parse(Least, old.StandbyLeastMb), StandbyFreeBelowMb = Parse(Below, old.StandbyFreeBelowMb),
                StandbyWindowsToo = WindowsToo.IsChecked == true, StandbyWindowsMinutes = Parse(WindowsMinutes, old.StandbyWindowsMinutes),
                GameFolders = Folders.Text.Split('\n').ToList(), GameNames = Names.Text.Split('\n').ToList(), IgnoredNames = IgnoredNames.Text.Split('\n').ToList()
            };
            s.Normalize();
            _c.Changed(s);
            s.Save();
            Fields();
            ShowState();
        }

        async void StartChanged(object sender, RoutedEventArgs a)
        {
            bool on = WithWindows.IsChecked == true;
            WithWindows.IsEnabled = false;
            bool ok = await Task.Run(() => Autostart.Set(on));
            WithWindows.IsEnabled = true;
            if (!ok) { WithWindows.IsChecked = !on; AppNote.Text = "Windows did not accept the change. The log may have the reason."; }
        }

        async Task Read()
        {
            if (_reading) return;
            _reading = true;
            try
            {
                var m = await Task.Run(() => StandbyMemory.Read());
                UseCard.Visibility = m.Ok ? Visibility.Visible : Visibility.Collapsed;
                // The few modified pages wait to be written to the drive; they count as in use here.
                long used = m.InUseMb + m.ModifiedMb;
                long[] parts = { used, m.StandbyMb, m.FreeMb };
                for (int i = 0; i < 3; i++) Bar.ColumnDefinitions[i].Width = new GridLength(Math.Max(0, parts[i]), GridUnitType.Star);
                InUse.Text = m.Ok ? MemoryMapRules.Size(used << 20) : "–";
                Standby.Text = StandbyPart.Text = m.Ok ? MemoryMapRules.Size(m.StandbyMb << 20) : "–";
                Free.Text = m.Ok ? MemoryMapRules.Size(m.FreeMb << 20) : "–";
                var limits = _c.Settings;
                Verdict.Text = !m.Ok ? "" : m.StandbyMb < limits.StandbyLeastMb ? "There is almost nothing to clean."
                    : m.FreeMb >= limits.StandbyFreeBelowMb ? "Enough memory is free. You do not need to clean now."
                    : "Free memory is low. That is normal; clean if a game stutters.";
                RailFree.Text = m.Ok ? Free.Text + " free" : "";
                Status.Text = m.Ok ? StandbyMemory.Last(string.Format) : "Windows did not report its memory lists.";
                ShowState();
            }
            finally { _reading = false; }
        }

        void ShowState()
        {
            bool game = _c.Games.Running;
            var s = _c.Settings;
            var when = new[] { s.StandbyClosedGame ? "after a game or demanding program" : null, s.StandbyIdle || s.StandbyWindowsToo ? "when the PC is not in use" : null, s.StandbyInGame ? "during a game" : null }.Where(x => x != null).ToList();
            var demanding = BusyPrograms.HotNames();
            bool working = !game && demanding.Count > 0;
            string names = string.Join(", ", demanding), waiting = string.Join(", ", BusyPrograms.ClosedNames(s.StandbyAfterGameMinutes));
            Hero.Background = RailMark.Background = game || working ? Playing : Calm;
            Now.Text = game ? "Running now: " + _c.Games.Names + ". Its files stay in memory."
                : working ? "Demanding now: " + names + ". Its files stay in memory."
                : when.Count == 0 ? "Cleans only when you ask."
                : "Cleans by itself " + (when.Count == 1 ? when[0] : string.Join(", ", when.Take(when.Count - 1)) + " and " + when.Last()) + ".";
            RailState.Text = game ? "Game running" : working ? "Program working" : when.Count == 0 ? "Manual" : "Automatic";
            GamesNow.Text = game ? "Running now: " + _c.Games.Names : "No game is running";
            Demanding.Text = demanding.Count == 0 ? "" : "Demanding now: " + names + "." + (waiting.Length == 0 ? "" : " Cleaning up after " + waiting + " waits for this.");
        }

        async void CleanNow(object sender, RoutedEventArgs a)
        {
            Clean.IsEnabled = false;
            try { await Task.Run(() => _c.CleanNow("asked for")); }
            catch (Exception ex) { Log.Warn("Clean now: " + ex); }
            finally { Clean.IsEnabled = true; }
            await Read();
        }

        async void Look(object sender, RoutedEventArgs a)
        {
            LookButton.IsEnabled = false;
            MapStatus.Text = "Looking...";
            try { ShowMap(await MemoryMap.Scan(_c.Games.Folders)); }
            catch (Exception ex) { MapStatus.Text = MemoryMap.NotReadable; Log.Warn("Memory map: " + ex); }
            finally { LookButton.IsEnabled = true; }
        }

        internal void ShowMap(MapResult r)
        {
            Rows.Children.Clear();
            if (r.Error != null) { MapStatus.Text = r.Error; return; }
            MapStatus.Text = MemoryMapRules.Size(r.Total) + " in standby memory at " + r.At.ToString("HH:mm:ss") + "." + (r.NoNames ? " Windows did not give the names of the files, so they are one line." : "");
            long most = r.Groups.Count == 0 ? 1 : Math.Max(1, r.Groups[0].Bytes);
            foreach (var g in r.Groups.Take(Shown)) Rows.Children.Add(Row(NameOf(g), g, most));
            if (r.Groups.Count > Shown) Rows.Children.Add(Row(r.Groups.Count - Shown + " smaller ones", new MapGroup { Bytes = r.Groups.Skip(Shown).Sum(g => g.Bytes) }, most));
        }

        static string NameOf(MapGroup g)
        {
            switch (g.Kind)
            {
                case MapKind.Files: return g.Name;
                case MapKind.Program: return g.Name.Length > 0 ? g.Name + " (the program's own data)" : "Data of programs that have ended";
                case MapKind.Shared: return "Data shared between programs";
                case MapKind.FileSystem: return "Folders and file lists of the drives";
                case MapKind.System: return "Windows itself";
                default: return "Files without a known name";
            }
        }

        static FrameworkElement Row(string name, MapGroup g, long most)
        {
            bool opens = g.Files.Count > 0;
            // The header of a fold-out is only as wide as its content, so the width is fixed.
            var line = new Grid { Width = 600, HorizontalAlignment = HorizontalAlignment.Left };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) });
            line.ColumnDefinitions.Add(new ColumnDefinition());
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            var track = new Grid();
            double share = Math.Min(1, g.Bytes / (double)most);
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(share, GridUnitType.Star) });
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - share, GridUnitType.Star) });
            track.Children.Add(new Border { Background = Fill, Height = 10, MinWidth = 2, CornerRadius = new CornerRadius(3), VerticalAlignment = VerticalAlignment.Center });
            var size = new TextBlock { Text = MemoryMapRules.Size(g.Bytes), TextAlignment = TextAlignment.Right };
            Grid.SetColumn(track, 1);
            Grid.SetColumn(size, 2);
            line.Children.Add(new TextBlock { Text = name, ToolTip = name, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 12, 0) });
            line.Children.Add(track);
            line.Children.Add(size);
            // In line with the names of the rows that open.
            if (!opens) { line.Margin = new Thickness(18, 5, 0, 5); return line; }

            var files = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            foreach (var f in g.Files)
            {
                var row = new DockPanel { Width = 600, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 1, 0, 1) };
                var bytes = new TextBlock { Text = MemoryMapRules.Size(f.Bytes), Foreground = Muted, Width = 90, TextAlignment = TextAlignment.Right };
                DockPanel.SetDock(bytes, Dock.Right);
                row.Children.Add(bytes);
                row.Children.Add(new TextBlock { Text = f.Path, ToolTip = f.Path, Foreground = Muted, TextTrimming = TextTrimming.CharacterEllipsis });
                files.Children.Add(row);
            }
            var fold = new Expander { Header = line, Content = files, Margin = new Thickness(0, 1, 0, 1) };
            AutomationProperties.SetName(fold, name + ", " + size.Text);
            return fold;
        }
    }
}
