using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using TuxDdsLib.Logging;

namespace TuxDdsGui.Views;

public partial class LogWindow : Window
{
    private enum LogFilterLevel
    {
        All,
        Information,
        Warning,
        Error
    }

    private string _rawLogContent = string.Empty;
    private LogFilterLevel _activeLevel = LogFilterLevel.All;

    public LogWindow()
    {
        InitializeComponent();

        TbSearchFilter.TextChanged += (_, _) => ApplyFilter();
        LoadLogFile();
    }

    internal void LoadLogFile()
    {
        TbLogStatus.Text = TuxLogger.LogFilePath;

        if (File.Exists(TuxLogger.LogFilePath))
        {
            _rawLogContent = TuxLogger.ReadLogFile();
        }
        else
        {
            _rawLogContent = string.Empty;
        }

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        if (string.IsNullOrEmpty(_rawLogContent))
        {
            TbLogContent.Text = string.Empty;
            TbLineCount.Text = "0 lines";
            return;
        }

        var search = TbSearchFilter.Text?.Trim();
        var allLines = _rawLogContent.Split(["\r\n", "\n"], StringSplitOptions.None);
        var totalNonEmpty = allLines.Count(line => !string.IsNullOrWhiteSpace(line));

        if (_activeLevel == LogFilterLevel.All && string.IsNullOrEmpty(search))
        {
            TbLogContent.Text = _rawLogContent;
            TbLineCount.Text = $"{totalNonEmpty} lines";
            return;
        }

        var filtered = allLines.Where(line =>
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return false;
            }

            if (_activeLevel != LogFilterLevel.All && !MatchesLevel(line, _activeLevel))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(search) &&
                !line.Contains(search, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            return true;
        }).ToArray();

        TbLogContent.Text = string.Join(Environment.NewLine, filtered);
        TbLineCount.Text = $"{filtered.Length} / {totalNonEmpty} lines";
    }

    private static bool MatchesLevel(string line, LogFilterLevel level) => level switch
    {
        LogFilterLevel.Information => line.Contains("[INFORMATION]", StringComparison.OrdinalIgnoreCase),
        LogFilterLevel.Warning => line.Contains("[WARNING]", StringComparison.OrdinalIgnoreCase),
        LogFilterLevel.Error => line.Contains("[ERROR]", StringComparison.OrdinalIgnoreCase)
                                || line.Contains("[CRITICAL]", StringComparison.OrdinalIgnoreCase),
        _ => true
    };

    private void SetActiveFilter(LogFilterLevel level)
    {
        _activeLevel = level;
        TgFilterAll.IsChecked = level == LogFilterLevel.All;
        TgFilterInfo.IsChecked = level == LogFilterLevel.Information;
        TgFilterWarning.IsChecked = level == LogFilterLevel.Warning;
        TgFilterError.IsChecked = level == LogFilterLevel.Error;
        ApplyFilter();
    }

    private void OnFilterAllClick(object? sender, RoutedEventArgs e) => SetActiveFilter(LogFilterLevel.All);

    private void OnFilterInfoClick(object? sender, RoutedEventArgs e) => SetActiveFilter(LogFilterLevel.Information);

    private void OnFilterWarningClick(object? sender, RoutedEventArgs e) => SetActiveFilter(LogFilterLevel.Warning);

    private void OnFilterErrorClick(object? sender, RoutedEventArgs e) => SetActiveFilter(LogFilterLevel.Error);

    private void OnRefreshClick(object? sender, RoutedEventArgs e)
    {
        LoadLogFile();
        TbLogStatus.Text = $"Reloaded: {TuxLogger.LogFilePath}";
    }

    private async void OnCopyAllClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard != null)
            {
                await clipboard.SetTextAsync(TbLogContent.Text ?? string.Empty);
                TbLogStatus.Text = "Copied log content to clipboard.";
            }
        }
        catch (Exception ex)
        {
            TbLogStatus.Text = $"Failed to copy: {ex.Message}";
        }
    }

    private void OnOpenLogFolderClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var directory = Path.GetDirectoryName(TuxLogger.LogFilePath);
            if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = directory,
                    UseShellExecute = true
                });
            }
            else
            {
                TbLogStatus.Text = "Log folder does not exist yet.";
            }
        }
        catch (Exception ex)
        {
            TbLogStatus.Text = $"Failed to open folder: {ex.Message}";
        }
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
