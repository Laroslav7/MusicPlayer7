using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace MusicPlayer7;

public partial class MainWindow : Window
{
    private readonly MediaPlayer _player = new();
    private readonly DispatcherTimer _timer;
    private readonly List<string> _playlist = new();

    private int _currentIndex;
    private bool _isPaused;
    private bool _isLooping;
    private bool _isDragging;
    private bool _isFullscreen;
    private WindowState _previousWindowState = WindowState.Normal;

    private TimeSpan _trackLength = TimeSpan.Zero;
    private TimeSpan _pendingSeek = TimeSpan.Zero;

    public MainWindow()
    {
        InitializeComponent();

        _player.MediaOpened += Player_OnMediaOpened;
        _player.MediaEnded += Player_OnMediaEnded;

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(350)
        };
        _timer.Tick += Timer_OnTick;
        _timer.Start();

        LoadPlaylist();
        UpdateUiForPlaylist();

        if (_playlist.Count > 0)
        {
            PlayTrack(TimeSpan.Zero);
        }
    }

    private void LoadPlaylist()
    {
        var musicPath = Path.Combine(AppContext.BaseDirectory, "music");
        MusicFolderText.Text = musicPath;

        if (!Directory.Exists(musicPath))
        {
            Directory.CreateDirectory(musicPath);
        }

        _playlist.Clear();
        var allowed = new[] { "*.mp3", "*.wav", "*.flac", "*.wma", "*.aac", "*.m4a" };

        foreach (var pattern in allowed)
        {
            _playlist.AddRange(Directory.GetFiles(musicPath, pattern, SearchOption.TopDirectoryOnly));
        }

        _playlist.Sort(StringComparer.OrdinalIgnoreCase);
        PlaylistList.ItemsSource = _playlist.Select(Path.GetFileName).ToList();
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
        PlaylistList.IsEnabled = hasTracks;

        if (!hasTracks)
        {
            TrackNameText.Text = "Добавь музыку в папку ./music";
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
        PlaylistList.SelectedIndex = _currentIndex;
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

    private void ToggleFullscreen()
    {
        if (!_isFullscreen)
        {
            _previousWindowState = WindowState;
            WindowState = WindowState.Maximized;
            FullscreenButton.Content = "Оконный режим";
        }
        else
        {
            WindowState = _previousWindowState;
            FullscreenButton.Content = "Во весь экран";
        }

        _isFullscreen = !_isFullscreen;
    }

    private void OpenVideoWindow()
    {
        var videoWindow = new VideoWindow
        {
            Owner = this
        };
        videoWindow.Show();
    }

    private static void OpenSystemPage(string uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch
        {
            // no-op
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

    private void PlaylistList_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PlaylistList.SelectedIndex < 0 || PlaylistList.SelectedIndex == _currentIndex)
        {
            return;
        }

        _currentIndex = PlaylistList.SelectedIndex;
        PlayTrack(TimeSpan.Zero);
    }

    private void VideoButton_OnClick(object sender, RoutedEventArgs e) => OpenVideoWindow();

    private void BluetoothButton_OnClick(object sender, RoutedEventArgs e)
    {
        OpenSystemPage("ms-settings:bluetooth");
        OpenSystemPage("ms-settings:sound");
    }

    private void FullscreenButton_OnClick(object sender, RoutedEventArgs e) => ToggleFullscreen();

    private void MinimizeButton_OnClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void CloseButton_OnClick(object sender, RoutedEventArgs e) => Close();

    private void TitleBar_OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleFullscreen();
            return;
        }

        DragMove();
    }
}
