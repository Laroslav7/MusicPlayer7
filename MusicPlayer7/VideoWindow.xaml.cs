using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace MusicPlayer7;

public partial class VideoWindow : Window
{
    private readonly List<string> _videos = new();

    public VideoWindow()
    {
        InitializeComponent();
        LoadVideoList();
    }

    private void LoadVideoList()
    {
        var videoPath = Path.Combine(AppContext.BaseDirectory, "video");
        VideoFolderText.Text = videoPath;

        if (!Directory.Exists(videoPath))
        {
            Directory.CreateDirectory(videoPath);
        }

        _videos.Clear();
        var patterns = new[] { "*.mp4", "*.mkv", "*.avi", "*.mov", "*.wmv", "*.webm" };

        foreach (var pattern in patterns)
        {
            _videos.AddRange(Directory.GetFiles(videoPath, pattern, SearchOption.TopDirectoryOnly));
        }

        _videos.Sort(StringComparer.OrdinalIgnoreCase);
        VideoList.ItemsSource = _videos.Select(Path.GetFileName).ToList();
    }

    private void PlayVideo(string path)
    {
        VideoPlayer.Source = new Uri(path, UriKind.Absolute);
        VideoPlayer.Play();
    }

    private void OpenFileButton_OnClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Video Files|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.webm"
        };

        if (dialog.ShowDialog() == true)
        {
            PlayVideo(dialog.FileName);
        }
    }

    private void OpenFolderButton_OnClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "video")) { UseShellExecute = true });
        }
        catch
        {
            // no-op
        }
    }

    private void OpenYoutubeButton_OnClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://www.youtube.com") { UseShellExecute = true });
        }
        catch
        {
            // no-op
        }
    }

    private void VideoList_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (VideoList.SelectedIndex < 0 || VideoList.SelectedIndex >= _videos.Count)
        {
            return;
        }

        PlayVideo(_videos[VideoList.SelectedIndex]);
    }
}
