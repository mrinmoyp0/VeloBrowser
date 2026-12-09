using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using Microsoft.Web.WebView2.Core;

namespace VeloBrowser.Models;

public sealed class DownloadItemModel : INotifyPropertyChanged
{
    private CoreWebView2DownloadOperation? _operation;
    private long _bytesReceived;
    private long? _totalBytes;
    private string _stateText = "Starting";
    private bool _isCompleted;
    private bool _isInProgress = true;
    private bool _isPaused;
    private bool _canResume;

    public DownloadItemModel(
        string fileName,
        string sourceUrl,
        string filePath,
        bool isIncognito,
        CoreWebView2DownloadOperation? operation = null)
    {
        FileName = fileName;
        SourceUrl = sourceUrl;
        FilePath = filePath;
        IsIncognito = isIncognito;
        StartedAt = DateTime.Now;
        if (operation is not null)
        {
            AttachOperation(operation);
        }
    }

    public string FileName { get; }
    public string SourceUrl { get; }
    public string FilePath { get; private set; }
    public bool IsIncognito { get; }
    public DateTime StartedAt { get; }

    public long BytesReceived
    {
        get => _bytesReceived;
        private set
        {
            if (_bytesReceived != value)
            {
                _bytesReceived = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ProgressPercent));
                OnPropertyChanged(nameof(ProgressSummary));
            }
        }
    }

    public long? TotalBytes
    {
        get => _totalBytes;
        private set
        {
            if (_totalBytes != value)
            {
                _totalBytes = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ProgressPercent));
                OnPropertyChanged(nameof(ProgressSummary));
            }
        }
    }

    public double ProgressPercent =>
        TotalBytes is > 0 ? Math.Clamp((double)BytesReceived / TotalBytes.Value * 100.0, 0, 100) : 0;

    public string ProgressSummary => TotalBytes is > 0
        ? $"{FormatBytes(BytesReceived)} / {FormatBytes(TotalBytes.Value)} ({ProgressPercent:F0}%)"
        : $"{FormatBytes(BytesReceived)}";

    public string StateText
    {
        get => _stateText;
        private set
        {
            if (_stateText != value)
            {
                _stateText = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsCompleted
    {
        get => _isCompleted;
        private set { if (_isCompleted != value) { _isCompleted = value; OnPropertyChanged(); } }
    }

    public bool IsInProgress
    {
        get => _isInProgress;
        private set { if (_isInProgress != value) { _isInProgress = value; OnPropertyChanged(); } }
    }

    public bool IsPaused
    {
        get => _isPaused;
        private set { if (_isPaused != value) { _isPaused = value; OnPropertyChanged(); } }
    }

    public bool CanResume
    {
        get => _canResume;
        private set { if (_canResume != value) { _canResume = value; OnPropertyChanged(); } }
    }

    public void AttachOperation(CoreWebView2DownloadOperation operation)
    {
        _operation = operation;
        FilePath = operation.ResultFilePath;
        TotalBytes = operation.TotalBytesToReceive > 0 ? (long)operation.TotalBytesToReceive : null;
        BytesReceived = operation.BytesReceived;
        SyncState();

        operation.BytesReceivedChanged += Operation_BytesReceivedChanged;
        operation.StateChanged += Operation_StateChanged;
    }

    private void Operation_BytesReceivedChanged(object? sender, object e)
    {
        if (_operation is null) return;
        BytesReceived = _operation.BytesReceived;
        if (_operation.TotalBytesToReceive > 0)
        {
            TotalBytes = (long)_operation.TotalBytesToReceive;
        }
    }

    private void Operation_StateChanged(object? sender, object e)
    {
        SyncState();
    }

    private void SyncState()
    {
        if (_operation is null) return;

        BytesReceived = _operation.BytesReceived;
        CanResume = _operation.CanResume;

        switch (_operation.State)
        {
            case CoreWebView2DownloadState.InProgress:
                IsInProgress = true;
                IsPaused = false;
                IsCompleted = false;
                StateText = "Downloading";
                break;

            case CoreWebView2DownloadState.Interrupted:
                IsInProgress = false;
                IsCompleted = false;
                if (_operation.InterruptReason == CoreWebView2DownloadInterruptReason.UserPaused)
                {
                    IsPaused = true;
                    StateText = "Paused";
                }
                else if (_operation.InterruptReason == CoreWebView2DownloadInterruptReason.UserCanceled)
                {
                    IsPaused = false;
                    StateText = "Canceled";
                }
                else
                {
                    IsPaused = false;
                    StateText = $"Interrupted ({_operation.InterruptReason})";
                }
                break;

            case CoreWebView2DownloadState.Completed:
                IsInProgress = false;
                IsPaused = false;
                IsCompleted = true;
                StateText = "Completed";
                DetachOperation();
                break;
        }
    }

    public void Pause()
    {
        if (_operation is { State: CoreWebView2DownloadState.InProgress })
        {
            _operation.Pause();
        }
    }

    public void Resume()
    {
        if (_operation is { CanResume: true })
        {
            _operation.Resume();
        }
    }

    public void Cancel()
    {
        if (_operation is not null && !IsCompleted)
        {
            _operation.Cancel();
        }
    }

    public void OpenFile()
    {
        if (!File.Exists(FilePath)) return;
        Process.Start(new ProcessStartInfo(FilePath) { UseShellExecute = true });
    }

    public void OpenFolder()
    {
        if (File.Exists(FilePath))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{FilePath}\"") { UseShellExecute = true });
            return;
        }

        var dir = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
        }
    }

    private void DetachOperation()
    {
        if (_operation is null) return;
        _operation.BytesReceivedChanged -= Operation_BytesReceivedChanged;
        _operation.StateChanged -= Operation_StateChanged;
        _operation = null;
    }

    public static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB"];
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0 ? $"{value:0} {units[unit]}" : $"{value:0.##} {units[unit]}";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
