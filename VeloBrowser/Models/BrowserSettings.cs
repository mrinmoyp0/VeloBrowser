namespace VeloBrowser.Models;

public enum DnsMode
{
    System,
    SecureDoH,
    AutomaticDoH
}

public sealed record SearchEnginePreset(
    string Id,
    string Name,
    string UrlTemplate,
    string Keyword,
    string BadgeText
)
{
    public override string ToString() => Name;
}

public sealed record DnsProviderPreset(
    string Id,
    string Name,
    string DohTemplate,
    string ReferenceIp,
    string Description
)
{
    public override string ToString() => Name;
}

public sealed record ThemePreset(
    string Id,
    string Name,
    string AccentStartHex,
    string AccentMidHex,
    string AccentEndHex,
    string SurfaceHex,
    bool IsDark = false,
    string PrimaryTextHex = "#111111",
    string MutedTextHex = "#57534E",
    string CardSurfaceHex = "#FAF9F5",
    string BorderHex = "#C8C4B8",
    string HighlightHex = "#F24E1E",
    string HighlightEndHex = "#EA580C"
)
{
    public override string ToString() => Name;
}

public sealed record FavoriteLink(
    string Id,
    string Title,
    string Url,
    string Tag,
    string GlassColorId
);

public sealed class BrowserSettings
{
    public string SelectedSearchEngineId { get; set; } = "duckduckgo";
    public List<SearchEnginePreset> CustomSearchEngines { get; set; } = [];

    public DnsMode DnsMode { get; set; } = DnsMode.System;
    public string DnsProviderId { get; set; } = "system";
    public string CustomDnsInput { get; set; } = string.Empty;

    public bool AdBlockEnabled { get; set; } = true;
    public bool BlockInPagePushAndPopups { get; set; } = true;
    public bool CosmeticAdBlockEnabled { get; set; } = true;
    public bool AutoUpdateFilterLists { get; set; } = true;
    public DateTime? LastFilterUpdateUtc { get; set; }
    public List<string> AdBlockAllowlist { get; set; } = [];

    public bool EcoModeEnabled { get; set; } = true;
    public bool DeepUnloadEnabled { get; set; } = true;
    public int TabSleepTimeoutSeconds { get; set; } = 60;

    public string DownloadDirectory { get; set; } = string.Empty;
    public bool PromptDownloadLocation { get; set; } = false;

    public string ThemeId { get; set; } = "studio-bone";
    public bool EnableStartupAnimation { get; set; } = true;
    public bool StartIncognitoByDefault { get; set; } = false;
    public bool RestoreSessionTabs { get; set; } = true;

    // Null means first launch -> seed default quick links; empty list means user removed all favorites
    public List<FavoriteLink>? Favorites { get; set; }

    public BrowserSettings Clone()
    {
        return new BrowserSettings
        {
            SelectedSearchEngineId = SelectedSearchEngineId,
            CustomSearchEngines = [.. CustomSearchEngines],
            DnsMode = DnsMode,
            DnsProviderId = DnsProviderId,
            CustomDnsInput = CustomDnsInput,
            AdBlockEnabled = AdBlockEnabled,
            BlockInPagePushAndPopups = BlockInPagePushAndPopups,
            CosmeticAdBlockEnabled = CosmeticAdBlockEnabled,
            AutoUpdateFilterLists = AutoUpdateFilterLists,
            LastFilterUpdateUtc = LastFilterUpdateUtc,
            AdBlockAllowlist = [.. AdBlockAllowlist],
            EcoModeEnabled = EcoModeEnabled,
            DeepUnloadEnabled = DeepUnloadEnabled,
            TabSleepTimeoutSeconds = TabSleepTimeoutSeconds,
            DownloadDirectory = DownloadDirectory,
            PromptDownloadLocation = PromptDownloadLocation,
            ThemeId = ThemeId,
            EnableStartupAnimation = EnableStartupAnimation,
            StartIncognitoByDefault = StartIncognitoByDefault,
            RestoreSessionTabs = RestoreSessionTabs,
            Favorites = Favorites is null ? null : [.. Favorites]
        };
    }
}
