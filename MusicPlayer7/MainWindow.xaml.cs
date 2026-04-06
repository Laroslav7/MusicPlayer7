using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace MusicPlayer7;

public partial class MainWindow : Window
{
    private const int HotkeyPrev = 1;
    private const int HotkeyNext = 2;
    private const int HotkeyBack = 3;
    private const int HotkeyForward = 4;
    private const int WmHotkey = 0x0312;

    private readonly MediaPlayer _player = new();
    private readonly DispatcherTimer _timer;
    private readonly List<string> _playlist = new();
    private Forms.NotifyIcon? _trayIcon;
    private HwndSource? _source;

    private int _currentIndex;
    private bool _isPaused;
    private bool _isLooping;
    private bool _isDragging;
    private bool _hotkeysEnabled = true;
    private bool _allowClose;
    private TimeSpan _trackLength = TimeSpan.Zero;
    private TimeSpan _pendingSeek = TimeSpan.Zero;

    public MainWindow()
    {
        InitializeComponent();

        _player.MediaOpened += Player_OnMediaOpened;
        _player.MediaEnded += Player_OnMediaEnded;

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        _timer.Tick += Timer_OnTick;
        _timer.Start();

        LoadPlaylist();
        UpdateUiForPlaylist();

        if (_playlist.Count > 0)
        {
            PlayTrack(TimeSpan.Zero);
        }

        CreateTrayIcon();
        SourceInitialized += OnSourceInitialized;
        Closing += OnClosing;
        Closed += OnClosed;
    }

    private void LoadPlaylist()
    {
        var musicPath = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        if (!Directory.Exists(musicPath))
        {
            return;
        }

        _playlist.Clear();
        _playlist.AddRange(Directory.GetFiles(musicPath, "*.mp3").OrderBy(p => p, StringComparer.OrdinalIgnoreCase));
        _currentIndex = 0;
    }

    private void UpdateUiForPlaylist()
    {
        var hasTracks = _playlist.Count > 0;
        PrevButton.IsEnabled = hasTracks;
        PlayButton.IsEnabled = hasTracks;
        NextButton.IsEnabled = hasTracks;
        LoopCheckBox.IsEnabled = hasTracks;
        SeekSlider.IsEnabled = hasTracks;

        if (!hasTracks)
        {
            TrackNameText.Text = "Нет MP3 в папке Музыка";
            TimeText.Text = "00:00 / 00:00";
            PlayButton.Content = "▶";
            SeekSlider.Value = 0;
        }
    }

    private void PlayTrack(TimeSpan startTime)
    {
        if (_playlist.Count == 0)
        {
            return;
        }

        var path = _playlist[_currentIndex];
        _pendingSeek = startTime;
        _player.Open(new Uri(path, UriKind.Absolute));
        _player.Play();
        _isPaused = false;

        TrackNameText.Text = Path.GetFileName(path);
        PlayButton.Content = "⏸";
    }

    private void Player_OnMediaOpened(object? sender, EventArgs e)
    {
        if (_player.NaturalDuration.HasTimeSpan)
        {
            _trackLength = _player.NaturalDuration.TimeSpan;
            SeekSlider.Maximum = Math.Max(1, _trackLength.TotalSeconds);
        }
        else
        {
            _trackLength = TimeSpan.Zero;
            SeekSlider.Maximum = 100;
        }

        if (_pendingSeek > TimeSpan.Zero)
        {
            _player.Position = _pendingSeek;
            _pendingSeek = TimeSpan.Zero;
        }
    }

    private void Player_OnMediaEnded(object? sender, EventArgs e)
    {
        if (_isLooping)
        {
            PlayTrack(TimeSpan.Zero);
        }
        else
        {
            NextTrack();
        }
    }

    private void Timer_OnTick(object? sender, EventArgs e)
    {
        if (_playlist.Count == 0)
        {
            return;
        }

        var position = _player.Position;
        if (!_isDragging)
        {
            SeekSlider.Value = Math.Min(SeekSlider.Maximum, position.TotalSeconds);
        }

        TimeText.Text = $"{FormatTime(position)} / {FormatTime(_trackLength)}";
    }

    private static string FormatTime(TimeSpan time)
    {
        if (time.TotalHours >= 1)
        {
            return time.ToString(@"hh\:mm\:ss");
        }

        return time.ToString(@"mm\:ss");
    }

    private void TogglePause()
    {
        if (_playlist.Count == 0)
        {
            return;
        }

        if (_isPaused)
        {
            _player.Play();
            _isPaused = false;
            PlayButton.Content = "⏸";
        }
        else
        {
            _player.Pause();
            _isPaused = true;
            PlayButton.Content = "▶";
        }
    }

    private void NextTrack()
    {
        if (_playlist.Count == 0)
        {
            return;
        }

        _currentIndex = (_currentIndex + 1) % _playlist.Count;
        PlayTrack(TimeSpan.Zero);
    }

    private void PrevTrack()
    {
        if (_playlist.Count == 0)
        {
            return;
        }

        _currentIndex = (_currentIndex - 1 + _playlist.Count) % _playlist.Count;
        PlayTrack(TimeSpan.Zero);
    }

    private void SeekRelative(int seconds)
    {
        if (_playlist.Count == 0 || _trackLength == TimeSpan.Zero)
        {
            return;
        }

        var newPos = _player.Position + TimeSpan.FromSeconds(seconds);
        if (newPos < TimeSpan.Zero)
        {
            newPos = TimeSpan.Zero;
        }

        if (newPos >= _trackLength)
        {
            NextTrack();
            return;
        }

        _player.Position = newPos;
        if (!_isPaused)
        {
            _player.Play();
        }
    }

    private void CreateTrayIcon()
    {
        _trayIcon = new Forms.NotifyIcon
        {
            Text = "Windows Media Player Pro",
            Icon = System.Drawing.SystemIcons.Information,
            Visible = true,
            ContextMenuStrip = new Forms.ContextMenuStrip()
        };

        _trayIcon.ContextMenuStrip.Items.Add("Развернуть", null, (_, _) => ShowFromTray());
        _trayIcon.ContextMenuStrip.Items.Add("Выход", null, (_, _) => ExitFromTray());
        _trayIcon.DoubleClick += (_, _) => ShowFromTray();
    }

    private void HideToTray()
    {
        Hide();
        ShowInTaskbar = false;
        _hotkeysEnabled = false;
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
        ShowInTaskbar = true;
        _hotkeysEnabled = true;
    }

    private void ExitFromTray()
    {
        _allowClose = true;
        Close();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        _source?.AddHook(WndProc);

        RegisterHotKey(HotkeyPrev, Key.Left);
        RegisterHotKey(HotkeyNext, Key.Right);
        RegisterHotKey(HotkeyBack, Key.Down);
        RegisterHotKey(HotkeyForward, Key.Up);
    }

    private void RegisterHotKey(int id, Key key)
    {
        var vk = KeyInterop.VirtualKeyFromKey(key);
        RegisterHotKey(new WindowInteropHelper(this).Handle, id, 0, vk);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && _hotkeysEnabled)
        {
            var id = wParam.ToInt32();
            switch (id)
            {
                case HotkeyNext:
                    NextTrack();
                    handled = true;
                    break;
                case HotkeyPrev:
                    PrevTrack();
                    handled = true;
                    break;
                case HotkeyForward:
                    SeekRelative(5);
                    handled = true;
                    break;
                case HotkeyBack:
                    SeekRelative(-5);
                    handled = true;
                    break;
            }
        }

        return IntPtr.Zero;
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            HideToTray();
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _trayIcon?.Dispose();
        if (_source != null)
        {
            UnregisterHotKey(_source.Handle, HotkeyPrev);
            UnregisterHotKey(_source.Handle, HotkeyNext);
            UnregisterHotKey(_source.Handle, HotkeyBack);
            UnregisterHotKey(_source.Handle, HotkeyForward);
        }
    }

    private void PlayButton_OnClick(object sender, RoutedEventArgs e) => TogglePause();

    private void NextButton_OnClick(object sender, RoutedEventArgs e) => NextTrack();

    private void PrevButton_OnClick(object sender, RoutedEventArgs e) => PrevTrack();

    private void LoopCheckBox_OnChecked(object sender, RoutedEventArgs e)
    {
        _isLooping = LoopCheckBox.IsChecked == true;
    }

    private void SeekSlider_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isDragging)
        {
            var preview = TimeSpan.FromSeconds(SeekSlider.Value);
            TimeText.Text = $"{FormatTime(preview)} / {FormatTime(_trackLength)}";
        }
    }

    private void SeekSlider_OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_playlist.Count == 0)
        {
            return;
        }

        _isDragging = false;
        _player.Position = TimeSpan.FromSeconds(SeekSlider.Value);
        if (!_isPaused)
        {
            _player.Play();
        }
    }

    private void SeekSlider_OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isDragging = true;
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, int vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
