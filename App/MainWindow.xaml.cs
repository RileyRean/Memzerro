using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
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
        static readonly Brush Fill = new SolidColorBrush(Color.FromRgb(0x7C, 0x86, 0x94));
        readonly Cleaner _c;
        readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        bool _reading;

        public MainWindow(Cleaner c)
        {
            _c = c;
            InitializeComponent();
            Title = App.Name;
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

        void Fields()
        {
            var s = _c.Settings;
            AfterGame.IsChecked = s.StandbyAfterGame; Idle.IsChecked = s.StandbyIdle; InGame.IsChecked = s.StandbyInGame;
            AfterMinutes.Text = Num(s.StandbyAfterGameMinutes); IdleMinutes.Text = Num(s.StandbyIdleMinutes);
            Least.Text = Num(s.StandbyLeastMb); Below.Text = Num(s.StandbyFreeBelowMb);
            Folders.Text = string.Join(Environment.NewLine, s.GameFolders);
            Names.Text = string.Join(Environment.NewLine, s.GameNames);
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
                StandbyAfterGame = AfterGame.IsChecked == true, StandbyIdle = Idle.IsChecked == true, StandbyInGame = InGame.IsChecked == true,
                StandbyAfterGameMinutes = Parse(AfterMinutes, old.StandbyAfterGameMinutes), StandbyIdleMinutes = Parse(IdleMinutes, old.StandbyIdleMinutes),
                StandbyLeastMb = Parse(Least, old.StandbyLeastMb), StandbyFreeBelowMb = Parse(Below, old.StandbyFreeBelowMb),
                GameFolders = Folders.Text.Split('\n').ToList(), GameNames = Names.Text.Split('\n').ToList()
            };
            s.Normalize();
            _c.Changed(s);
            s.Save();
            Fields();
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
                Bar.Visibility = m.Ok ? Visibility.Visible : Visibility.Collapsed;
                // The few modified pages wait to be written to the drive; they count as in use here.
                long used = m.InUseMb + m.ModifiedMb;
                long[] parts = { used, m.StandbyMb, m.FreeMb };
                for (int i = 0; i < 3; i++) Bar.ColumnDefinitions[i].Width = new GridLength(Math.Max(0, parts[i]), GridUnitType.Star);
                InUse.Text = m.Ok ? MemoryMapRules.Size(used << 20) : "–";
                Standby.Text = m.Ok ? MemoryMapRules.Size(m.StandbyMb << 20) : "–";
                Free.Text = m.Ok ? MemoryMapRules.Size(m.FreeMb << 20) : "–";
                Status.Text = m.Ok ? StandbyMemory.Last(string.Format) : "Windows did not report its memory lists.";
                GamesNow.Text = _c.Games.Running ? "Running now: " + _c.Games.Names : "No game is running.";
            }
            finally { _reading = false; }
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
            var line = new Grid { Margin = new Thickness(0, 4, 0, 4), Background = Brushes.Transparent };
            line.ColumnDefinitions.Add(new ColumnDefinition());
            line.ColumnDefinitions.Add(new ColumnDefinition());
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            var track = new Grid();
            double share = Math.Min(1, g.Bytes / (double)most);
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(share, GridUnitType.Star) });
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - share, GridUnitType.Star) });
            track.Children.Add(new Border { Background = Fill, Height = 10, MinWidth = 2, CornerRadius = new CornerRadius(3) });
            var size = new TextBlock { Text = MemoryMapRules.Size(g.Bytes), TextAlignment = TextAlignment.Right };
            Grid.SetColumn(track, 1);
            Grid.SetColumn(size, 2);
            line.Children.Add(new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 12, 0) });
            line.Children.Add(track);
            line.Children.Add(size);
            line.ToolTip = g.Files.Count == 0 ? name : name + Environment.NewLine + string.Join(Environment.NewLine, g.Files.Select(f => MemoryMapRules.Size(f.Bytes) + "  " + f.Path));
            return line;
        }
    }
}
