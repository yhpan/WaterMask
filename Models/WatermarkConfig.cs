namespace WaterMask.Models;

public enum TemplateStyle
{
    ClassicBottomBar,
    BlurCard,
    PolaroidVintage,
    DarkCinema,
    InnerOverlay,
    RetroStamp
}

public enum WatermarkAnchor
{
    TopLeft,
    TopCenter,
    TopRight,
    MiddleLeft,
    Center,
    MiddleRight,
    BottomLeft,
    BottomCenter,
    BottomRight
}

public enum CanvasAspectRatio
{
    Auto,
    Square1x1,
    Portrait4x5,
    Portrait3x4,
    Landscape16x9
}

public enum BorderBarPosition
{
    Bottom,
    Top
}

public sealed class WatermarkConfig
{
    public TemplateStyle Template { get; set; } = TemplateStyle.ClassicBottomBar;
    public BorderBarPosition BarPosition { get; set; } = BorderBarPosition.Bottom;
    public CanvasAspectRatio AspectRatio { get; set; } = CanvasAspectRatio.Auto;

    // Frame & Background
    public string BackgroundColor { get; set; } = "#FFFFFF";
    public string PrimaryTextColor { get; set; } = "#1A1D24";
    public string SecondaryTextColor { get; set; } = "#6B7280";
    public string AccentColor { get; set; } = "#D97706";
    public double BorderPaddingPercent { get; set; } = 3.5;     // 0 - 20%
    public double BottomBarHeightPercent { get; set; } = 12.0;  // 5 - 28%
    public double CornerRadius { get; set; } = 0.0;             // 0 - 60 (relative to 1000px)
    public double ShadowIntensity { get; set; } = 0.35;         // 0 - 1.0
    public double BlurRadius { get; set; } = 45.0;              // 0 - 100
    public double BlurDimAmount { get; set; } = 0.25;           // 0 - 0.8 dark tint over blur

    // Typography & Watermark Content
    public string FontFamily { get; set; } = "Segoe UI";
    public double FontScale { get; set; } = 1.0;                // 0.5 - 2.2
    public double WatermarkOpacity { get; set; } = 1.0;         // 0.1 - 1.0
    public bool BoldPrimary { get; set; } = true;
    public bool ShowBrandLogo { get; set; } = true;
    public string BrandLogoOverride { get; set; } = "Auto";     // Auto, None, or Brand name
    public string CustomLogoPath { get; set; } = string.Empty;
    public double LogoScale { get; set; } = 1.0;                // 0.5 - 2.0

    // EXIF Fields & Format
    public bool ShowCameraName { get; set; } = true;
    public bool ShowLensName { get; set; } = true;
    public bool ShowExposureParams { get; set; } = true;
    public bool ShowDateTaken { get; set; } = true;
    public bool ShowDivider { get; set; } = true;
    public string PrimaryFormat { get; set; } = "{Camera}";
    public string SecondaryFormat { get; set; } = "{Lens}";
    public string ParamsFormat { get; set; } = "{Focal}  {Aperture}  {Shutter}  {ISO}";
    public string CustomSignature { get; set; } = string.Empty;

    // Inner Overlay / Custom Position (also supports fine offset in framed modes)
    public WatermarkAnchor Anchor { get; set; } = WatermarkAnchor.BottomLeft;
    public double OffsetXPercent { get; set; } = 0.0;           // -50 to +50%
    public double OffsetYPercent { get; set; } = 0.0;           // -50 to +50%
    public bool InnerPillBackdrop { get; set; } = true;
    public bool InnerTextShadow { get; set; } = true;

    // Export
    public int JpegQuality { get; set; } = 95;
    public bool ExportAsPng { get; set; } = false;
    public int MaxOutputEdge { get; set; } = 0;                 // 0 = Original full resolution
    public string FileSuffix { get; set; } = "_wm";

    public WatermarkConfig Clone() => (WatermarkConfig)MemberwiseClone();

    public void ApplyTemplateDefaults(TemplateStyle style)
    {
        Template = style;
        switch (style)
        {
            case TemplateStyle.ClassicBottomBar:
                BackgroundColor = "#FFFFFF";
                PrimaryTextColor = "#14171F";
                SecondaryTextColor = "#64748B";
                AccentColor = "#D97706";
                BorderPaddingPercent = 3.2;
                BottomBarHeightPercent = 12.0;
                CornerRadius = 0;
                ShadowIntensity = 0.0;
                WatermarkOpacity = 1.0;
                BarPosition = BorderBarPosition.Bottom;
                ShowBrandLogo = true;
                ShowDivider = true;
                ParamsFormat = "{Focal}  {Aperture}  {Shutter}  {ISO}";
                break;

            case TemplateStyle.BlurCard:
                BackgroundColor = "#14161D";
                PrimaryTextColor = "#F8FAFC";
                SecondaryTextColor = "#CBD5E1";
                AccentColor = "#38BDF8";
                BorderPaddingPercent = 7.5;
                BottomBarHeightPercent = 13.5;
                CornerRadius = 24;
                ShadowIntensity = 0.65;
                BlurRadius = 50;
                BlurDimAmount = 0.30;
                WatermarkOpacity = 1.0;
                BarPosition = BorderBarPosition.Bottom;
                ShowBrandLogo = true;
                ShowDivider = true;
                ParamsFormat = "{Focal}  {Aperture}  {Shutter}  {ISO}";
                break;

            case TemplateStyle.PolaroidVintage:
                BackgroundColor = "#F9F7F2";
                PrimaryTextColor = "#1F242D";
                SecondaryTextColor = "#78716C";
                AccentColor = "#B45309";
                BorderPaddingPercent = 5.5;
                BottomBarHeightPercent = 18.0;
                CornerRadius = 2;
                ShadowIntensity = 0.15;
                WatermarkOpacity = 1.0;
                BarPosition = BorderBarPosition.Bottom;
                ShowBrandLogo = false;
                ShowDivider = false;
                ParamsFormat = "{Focal} · {Aperture} · {Shutter} · {ISO}";
                break;

            case TemplateStyle.DarkCinema:
                BackgroundColor = "#111216";
                PrimaryTextColor = "#F1F5F9";
                SecondaryTextColor = "#94A3B8";
                AccentColor = "#EF4444";
                BorderPaddingPercent = 4.0;
                BottomBarHeightPercent = 13.0;
                CornerRadius = 0;
                ShadowIntensity = 0.0;
                WatermarkOpacity = 1.0;
                BarPosition = BorderBarPosition.Bottom;
                ShowBrandLogo = true;
                ShowDivider = true;
                ParamsFormat = "{Focal}  {Aperture}  {Shutter}  {ISO}";
                break;

            case TemplateStyle.InnerOverlay:
                BackgroundColor = "#000000";
                PrimaryTextColor = "#FFFFFF";
                SecondaryTextColor = "#E2E8F0";
                AccentColor = "#F59E0B";
                BorderPaddingPercent = 0;
                BottomBarHeightPercent = 0;
                CornerRadius = 0;
                ShadowIntensity = 0;
                WatermarkOpacity = 0.92;
                Anchor = WatermarkAnchor.BottomLeft;
                OffsetXPercent = 0;
                OffsetYPercent = 0;
                InnerPillBackdrop = true;
                InnerTextShadow = true;
                ShowBrandLogo = true;
                ShowDivider = true;
                ParamsFormat = "{Focal}  {Aperture}  {Shutter}  {ISO}";
                break;

            case TemplateStyle.RetroStamp:
                BackgroundColor = "#18181B";
                PrimaryTextColor = "#FF8C1A";
                SecondaryTextColor = "#FDBA74";
                AccentColor = "#FF6B00";
                BorderPaddingPercent = 0;
                BottomBarHeightPercent = 0;
                CornerRadius = 0;
                ShadowIntensity = 0;
                WatermarkOpacity = 0.95;
                Anchor = WatermarkAnchor.BottomRight;
                OffsetXPercent = 0;
                OffsetYPercent = 0;
                InnerPillBackdrop = false;
                InnerTextShadow = true;
                ShowBrandLogo = false;
                ShowDivider = false;
                ParamsFormat = "{Date}  {Focal} {Aperture} {Shutter} {ISO}";
                break;
        }
    }
}

public sealed class WatermarkPreset
{
    public string Name { get; set; } = string.Empty;
    public WatermarkConfig Config { get; set; } = new();
    public override string ToString() => Name;
}
