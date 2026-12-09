using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using Microsoft.Web.WebView2.Wpf;

namespace VeloBrowser.Models;

public sealed class BrowserTabItem : INotifyPropertyChanged
{
    private string _title = "New Tab";
    private string _url = "velo://newtab";
    private bool _isLoading;
    private bool _isSuspended;
    private bool _isAudioPlaying;
    private bool _isMuted;
    private int _blockedCount;
    private bool _canGoBack;
    private bool _canGoForward;
    private bool _isSelected;
    private ImageSource? _favicon;

    public BrowserTabItem(string initialUrl, bool isIncognito)
    {
        Id = Guid.NewGuid();
        Url = initialUrl;
        IsIncognito = isIncognito;
        Title = isIncognito ? "Incognito Tab" : "New Tab";
        LastActiveUtc = DateTime.UtcNow;
    }

    public Guid Id { get; }
    public bool IsIncognito { get; }
    public WebView2? WebView { get; set; }
    public bool IsInitialized { get; set; }
    public bool IsInitializing { get; set; }
    public DateTime LastActiveUtc { get; set; }
    public string? StealthScriptId { get; set; }
    public string? PendingBlockedRedirectUrl { get; set; }
    public string? AllowOnceHost { get; set; }

    public string Title
    {
        get => _title;
        set
        {
            var normalized = string.IsNullOrWhiteSpace(value) ? "New Tab" : value;
            if (_title != normalized)
            {
                _title = normalized;
                OnPropertyChanged();
            }
        }
    }

    public string Url
    {
        get => _url;
        set
        {
            if (_url != value)
            {
                _url = value;
                OnPropertyChanged();
            }
        }
    }

    public bool IsLoading
    {
        get => _isLoading;
        set { if (_isLoading != value) { _isLoading = value; OnPropertyChanged(); } }
    }

    public bool IsSuspended
    {
        get => _isSuspended;
        set
        {
            if (_isSuspended != value)
            {
                _isSuspended = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusGlyph));
            }
        }
    }

    public bool IsAudioPlaying
    {
        get => _isAudioPlaying;
        set
        {
            if (_isAudioPlaying != value)
            {
                _isAudioPlaying = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusGlyph));
            }
        }
    }

    public bool IsMuted
    {
        get => _isMuted;
        set
        {
            if (_isMuted != value)
            {
                _isMuted = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(StatusGlyph));
            }
        }
    }

    public string StatusGlyph =>
        IsSuspended ? "☾" :
        IsMuted ? "🔇" :
        IsAudioPlaying ? "🔊" :
        IsIncognito ? "🕵" : string.Empty;

    public int BlockedCount
    {
        get => _blockedCount;
        set { if (_blockedCount != value) { _blockedCount = value; OnPropertyChanged(); } }
    }

    public bool CanGoBack
    {
        get => _canGoBack;
        set { if (_canGoBack != value) { _canGoBack = value; OnPropertyChanged(); } }
    }

    public bool CanGoForward
    {
        get => _canGoForward;
        set { if (_canGoForward != value) { _canGoForward = value; OnPropertyChanged(); } }
    }

    public bool IsSelected
    {
        get => _isSelected;
        set { if (_isSelected != value) { _isSelected = value; OnPropertyChanged(); } }
    }

    public ImageSource? Favicon
    {
        get => _favicon;
        set { if (!Equals(_favicon, value)) { _favicon = value; OnPropertyChanged(); } }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
