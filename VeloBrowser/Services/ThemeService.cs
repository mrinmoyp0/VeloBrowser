using System.Windows;
using System.Windows.Media;
using VeloBrowser.Models;

namespace VeloBrowser.Services;

public static class ThemeService
{
    public static IReadOnlyList<ThemePreset> Presets { get; } =
    [
        new(
            Id: "studio-bone",
            Name: "Studio Bone (Gradient)",
            AccentStartHex: "#F4F3EE",
            AccentMidHex: "#EFECE3",
            AccentEndHex: "#F8DFD4",
            SurfaceHex: "#F4F3EE",
            IsDark: false,
            PrimaryTextHex: "#111111",
            MutedTextHex: "#57534E",
            CardSurfaceHex: "#FAF9F5",
            BorderHex: "#C9C5B8",
            HighlightHex: "#F24E1E",
            HighlightEndHex: "#EA580C"),
        new(
            Id: "studio-vermilion",
            Name: "Studio Vermilion Sunset",
            AccentStartHex: "#F4F3EE",
            AccentMidHex: "#FCE1D4",
            AccentEndHex: "#FDE68A",
            SurfaceHex: "#F6EFE9",
            IsDark: false,
            PrimaryTextHex: "#111111",
            MutedTextHex: "#57534E",
            CardSurfaceHex: "#FFFBF7",
            BorderHex: "#D6C5B8",
            HighlightHex: "#F24E1E",
            HighlightEndHex: "#D97706"),
        new(
            Id: "studio-emerald",
            Name: "Studio Emerald Paper",
            AccentStartHex: "#F4F3EE",
            AccentMidHex: "#E3F2E8",
            AccentEndHex: "#CCFBF1",
            SurfaceHex: "#F1F5F2",
            IsDark: false,
            PrimaryTextHex: "#111111",
            MutedTextHex: "#4B5563",
            CardSurfaceHex: "#F9FCFA",
            BorderHex: "#BFD4C6",
            HighlightHex: "#1D9E4A",
            HighlightEndHex: "#0D9488"),
        new(
            Id: "editorial-noir",
            Name: "Editorial Noir Gradient",
            AccentStartHex: "#0B0B0C",
            AccentMidHex: "#1D1310",
            AccentEndHex: "#43170B",
            SurfaceHex: "#0E0E10",
            IsDark: true,
            PrimaryTextHex: "#F4F3EE",
            MutedTextHex: "#A8A29E",
            CardSurfaceHex: "#181514",
            BorderHex: "#38302C",
            HighlightHex: "#F24E1E",
            HighlightEndHex: "#F59E0B")
    ];

    public static ThemePreset IncognitoPreset { get; } = new(
        Id: "incognito",
        Name: "Incognito Noir",
        AccentStartHex: "#09090B",
        AccentMidHex: "#1C1018",
        AccentEndHex: "#3F120A",
        SurfaceHex: "#0B0B0D",
        IsDark: true,
        PrimaryTextHex: "#F4F3EE",
        MutedTextHex: "#A8A29E",
        CardSurfaceHex: "#171316",
        BorderHex: "#3E2B2A",
        HighlightHex: "#F24E1E",
        HighlightEndHex: "#FB7185");

    public static ThemePreset Resolve(string? themeId, bool isIncognito)
    {
        if (isIncognito)
        {
            return IncognitoPreset;
        }

        foreach (var preset in Presets)
        {
            if (string.Equals(preset.Id, themeId, StringComparison.OrdinalIgnoreCase))
            {
                return preset;
            }
        }

        return Presets[0];
    }

    public static LinearGradientBrush CreateHeaderBrush(ThemePreset preset)
    {
        var c1 = ParseColor(preset.AccentStartHex);
        var c2 = ParseColor(preset.AccentMidHex);
        var c3 = ParseColor(preset.AccentEndHex);

        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 0.35),
            GradientStops =
            [
                new GradientStop(c1, 0.0),
                new GradientStop(c2, 0.55),
                new GradientStop(c3, 1.0)
            ]
        };
        brush.Freeze();
        return brush;
    }

    public static LinearGradientBrush CreateDrawerBrush(ThemePreset preset)
    {
        var c1 = ParseColor(preset.SurfaceHex);
        var c2 = ParseColor(preset.AccentMidHex);
        var c3 = ParseColor(preset.AccentEndHex);

        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0.4, 1),
            GradientStops =
            [
                new GradientStop(c1, 0.0),
                new GradientStop(c2, 0.65),
                new GradientStop(c3, 1.0)
            ]
        };
        brush.Freeze();
        return brush;
    }

    public static LinearGradientBrush CreateAccentGradientBrush(ThemePreset preset)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 0.8),
            GradientStops =
            [
                new GradientStop(ParseColor(preset.HighlightHex), 0.0),
                new GradientStop(ParseColor(preset.HighlightEndHex), 1.0)
            ]
        };
        brush.Freeze();
        return brush;
    }

    public static SolidColorBrush CreateBrush(string hex)
    {
        var brush = new SolidColorBrush(ParseColor(hex));
        brush.Freeze();
        return brush;
    }

    public static SolidColorBrush CreateSurfaceBrush(ThemePreset preset) => CreateBrush(preset.SurfaceHex);

    public static void ApplyWindowResources(ResourceDictionary resources, ThemePreset preset)
    {
        resources["StudioHeaderBrush"] = CreateHeaderBrush(preset);
        resources["StudioDrawerBrush"] = CreateDrawerBrush(preset);
        resources["StudioSurfaceBrush"] = CreateBrush(preset.SurfaceHex);
        resources["StudioCardBrush"] = CreateBrush(preset.CardSurfaceHex);
        resources["StudioTextBrush"] = CreateBrush(preset.PrimaryTextHex);
        resources["StudioMutedTextBrush"] = CreateBrush(preset.MutedTextHex);
        resources["StudioBorderBrush"] = CreateBrush(preset.BorderHex);
        resources["StudioAccentBrush"] = CreateBrush(preset.HighlightHex);
        resources["StudioAccentGradientBrush"] = CreateAccentGradientBrush(preset);

        resources["StudioOmniboxBrush"] = CreateBrush(preset.IsDark ? "#141211" : "#FFFFFF");
        resources["StudioButtonBgBrush"] = CreateBrush(preset.IsDark ? "#201B19" : "#E9E6DC");
        resources["StudioButtonHoverBrush"] = CreateBrush(preset.IsDark ? "#2F2724" : "#DDD9CC");
        resources["StudioTabInactiveBrush"] = CreateBrush(preset.IsDark ? "#171413" : "#EAE7DD");
        resources["StudioTabActiveBrush"] = CreateBrush(preset.IsDark ? "#25201E" : "#FFFFFF");
    }

    private static Color ParseColor(string hex) => (Color)ColorConverter.ConvertFromString(hex);
}
