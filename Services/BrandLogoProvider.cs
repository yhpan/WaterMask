using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WaterMask.Services;

public static class BrandLogoProvider
{
    private static readonly Dictionary<string, BitmapSource> CustomLogoCache = new(StringComparer.OrdinalIgnoreCase);

    public static readonly string[] SupportedBrands =
    [
        "Auto",
        "Sony",
        "Canon",
        "Nikon",
        "Fujifilm",
        "Leica",
        "Hasselblad",
        "Apple",
        "Lumix",
        "Olympus",
        "DJI",
        "Xiaomi",
        "Ricoh",
        "Pentax",
        "Sigma",
        "Huawei",
        "Generic",
        "None"
    ];

    public static double MeasureLogoWidth(string brand, double height, string? customLogoPath)
    {
        if (brand.Equals("None", StringComparison.OrdinalIgnoreCase))
            return 0;

        if (!string.IsNullOrWhiteSpace(customLogoPath) && File.Exists(customLogoPath))
        {
            var bmp = GetCustomLogo(customLogoPath);
            if (bmp != null && bmp.PixelHeight > 0)
                return height * ((double)bmp.PixelWidth / bmp.PixelHeight);
        }

        return brand.ToUpperInvariant() switch
        {
            "LEICA" => height * 1.15,
            "APPLE" => height * 0.95,
            "GENERIC" => height * 1.0,
            "HASSELBLAD" => height * 1.15,
            "XIAOMI" => height * 1.0,
            "NIKON" => height * 2.1,
            "SONY" => height * 2.35,
            "CANON" => height * 2.45,
            "FUJIFILM" => height * 2.8,
            "LUMIX" => height * 2.35,
            "OLYMPUS" => height * 2.55,
            "DJI" => height * 1.6,
            "RICOH" => height * 2.3,
            "PENTAX" => height * 2.45,
            "SIGMA" => height * 2.2,
            "HUAWEI" => height * 1.2,
            _ => height * 1.0
        };
    }

    public static void DrawLogo(
        DrawingContext dc,
        string brand,
        Rect bounds,
        Color primaryColor,
        Color accentColor,
        double dpi = 96.0,
        string? customLogoPath = null)
    {
        if (brand.Equals("None", StringComparison.OrdinalIgnoreCase) || bounds.Width <= 0 || bounds.Height <= 0)
            return;

        if (!string.IsNullOrWhiteSpace(customLogoPath) && File.Exists(customLogoPath))
        {
            var bmp = GetCustomLogo(customLogoPath);
            if (bmp != null)
            {
                dc.DrawImage(bmp, bounds);
                return;
            }
        }

        var b = brand.ToUpperInvariant();
        switch (b)
        {
            case "LEICA":
                DrawLeicaBadge(dc, bounds, dpi);
                break;
            case "NIKON":
                DrawNikonBadge(dc, bounds, primaryColor, dpi);
                break;
            case "SONY":
                DrawWordmarkBadge(dc, bounds, "SONY", "Georgia", FontWeights.Bold, primaryColor, accentColor, hasDot: true, dpi);
                break;
            case "CANON":
                DrawWordmarkBadge(dc, bounds, "Canon", "Georgia", FontWeights.ExtraBold, Color.FromRgb(188, 0, 36), accentColor, hasDot: false, dpi);
                break;
            case "FUJIFILM":
                DrawFujifilmBadge(dc, bounds, primaryColor, dpi);
                break;
            case "HASSELBLAD":
                DrawHasselbladBadge(dc, bounds, primaryColor, dpi);
                break;
            case "APPLE":
                DrawAppleCameraBadge(dc, bounds, primaryColor);
                break;
            case "XIAOMI":
                DrawXiaomiBadge(dc, bounds, dpi);
                break;
            case "DJI":
                DrawWordmarkBadge(dc, bounds, "DJI", "Segoe UI", FontWeights.Black, primaryColor, accentColor, hasDot: false, dpi, italic: true);
                break;
            case "LUMIX":
                DrawWordmarkBadge(dc, bounds, "LUMIX", "Segoe UI", FontWeights.Bold, primaryColor, Color.FromRgb(220, 38, 38), hasDot: true, dpi);
                break;
            case "OLYMPUS":
                DrawWordmarkBadge(dc, bounds, "OLYMPUS", "Segoe UI", FontWeights.Bold, primaryColor, Color.FromRgb(234, 179, 8), hasDot: false, dpi);
                break;
            case "RICOH":
                DrawWordmarkBadge(dc, bounds, "RICOH", "Segoe UI", FontWeights.ExtraBold, Color.FromRgb(207, 17, 45), accentColor, hasDot: false, dpi);
                break;
            case "PENTAX":
                DrawWordmarkBadge(dc, bounds, "PENTAX", "Segoe UI", FontWeights.ExtraBold, primaryColor, Color.FromRgb(220, 38, 38), hasDot: false, dpi);
                break;
            case "SIGMA":
                DrawWordmarkBadge(dc, bounds, "SIGMA", "Segoe UI", FontWeights.Bold, primaryColor, accentColor, hasDot: false, dpi);
                break;
            case "HUAWEI":
                DrawHuaweiBadge(dc, bounds, primaryColor);
                break;
            default:
                DrawApertureIcon(dc, bounds, primaryColor, accentColor);
                break;
        }
    }

    private static BitmapSource? GetCustomLogo(string path)
    {
        lock (CustomLogoCache)
        {
            if (CustomLogoCache.TryGetValue(path, out var cached))
                return cached;

            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.UriSource = new Uri(path, UriKind.Absolute);
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.EndInit();
                if (bi.CanFreeze) bi.Freeze();
                CustomLogoCache[path] = bi;
                return bi;
            }
            catch
            {
                return null;
            }
        }
    }

    private static void DrawLeicaBadge(DrawingContext dc, Rect bounds, double dpi)
    {
        var r = Math.Min(bounds.Width, bounds.Height) * 0.46;
        var center = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        var redBrush = new SolidColorBrush(Color.FromRgb(225, 29, 36));
        dc.DrawEllipse(redBrush, null, center, r, r);

        var ft = CreateFormattedText("Leica", "Georgia", FontWeights.Bold, FontStyles.Italic, r * 0.62, Colors.White, dpi);
        dc.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y - ft.Height / 2));
    }

    private static void DrawNikonBadge(DrawingContext dc, Rect bounds, Color primaryColor, double dpi)
    {
        var sq = bounds.Height * 0.84;
        var sqRect = new Rect(bounds.X, bounds.Y + (bounds.Height - sq) / 2, sq, sq);
        var yellow = new SolidColorBrush(Color.FromRgb(250, 204, 21));
        dc.DrawRoundedRectangle(yellow, null, sqRect, sq * 0.16, sq * 0.16);

        // Speed stripe accent inside yellow square
        var stripeBrush = new SolidColorBrush(Color.FromArgb(200, 15, 23, 42));
        dc.DrawRoundedRectangle(stripeBrush, null, new Rect(sqRect.X + sq * 0.18, sqRect.Y + sq * 0.35, sq * 0.64, sq * 0.11), sq * 0.05, sq * 0.05);
        dc.DrawRoundedRectangle(stripeBrush, null, new Rect(sqRect.X + sq * 0.28, sqRect.Y + sq * 0.56, sq * 0.44, sq * 0.10), sq * 0.05, sq * 0.05);

        var ft = CreateFormattedText("Nikon", "Segoe UI", FontWeights.ExtraBold, FontStyles.Italic, bounds.Height * 0.50, primaryColor, dpi);
        dc.DrawText(ft, new Point(sqRect.Right + bounds.Height * 0.18, bounds.Y + (bounds.Height - ft.Height) / 2));
    }

    private static void DrawFujifilmBadge(DrawingContext dc, Rect bounds, Color primaryColor, double dpi)
    {
        var ft = CreateFormattedText("FUJIFILM", "Segoe UI", FontWeights.Black, FontStyles.Normal, bounds.Height * 0.44, primaryColor, dpi);
        var textPos = new Point(bounds.X, bounds.Y + (bounds.Height - ft.Height) * 0.38);
        dc.DrawText(ft, textPos);

        // Signature Fujifilm accent underline
        var barH = Math.Max(1.5, bounds.Height * 0.09);
        var barY = textPos.Y + ft.Height + barH * 0.4;
        var green = new SolidColorBrush(Color.FromRgb(0, 147, 83));
        var red = new SolidColorBrush(Color.FromRgb(220, 38, 38));
        dc.DrawRectangle(green, null, new Rect(bounds.X, barY, ft.Width * 0.68, barH));
        dc.DrawRectangle(red, null, new Rect(bounds.X + ft.Width * 0.72, barY, ft.Width * 0.28, barH));
    }

    private static void DrawHasselbladBadge(DrawingContext dc, Rect bounds, Color primaryColor, double dpi)
    {
        var r = Math.Min(bounds.Width, bounds.Height) * 0.44;
        var center = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        var pen = new Pen(new SolidColorBrush(primaryColor), Math.Max(1.5, r * 0.16));
        dc.DrawEllipse(null, pen, center, r, r);

        var ft = CreateFormattedText("H", "Georgia", FontWeights.Bold, FontStyles.Normal, r * 1.05, primaryColor, dpi);
        dc.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y - ft.Height / 2));
    }

    private static void DrawAppleCameraBadge(DrawingContext dc, Rect bounds, Color primaryColor)
    {
        // Minimalist Pro Camera Triple-Lens Squircle Emblem
        var s = Math.Min(bounds.Width, bounds.Height) * 0.86;
        var rect = new Rect(bounds.X + (bounds.Width - s) / 2, bounds.Y + (bounds.Height - s) / 2, s, s);
        var pen = new Pen(new SolidColorBrush(primaryColor), Math.Max(1.4, s * 0.09));
        var fill = new SolidColorBrush(Color.FromArgb(30, primaryColor.R, primaryColor.G, primaryColor.B));
        dc.DrawRoundedRectangle(fill, pen, rect, s * 0.24, s * 0.24);

        var lensPen = new Pen(new SolidColorBrush(primaryColor), Math.Max(1.2, s * 0.08));
        var lr = s * 0.15;
        dc.DrawEllipse(null, lensPen, new Point(rect.X + s * 0.34, rect.Y + s * 0.34), lr, lr);
        dc.DrawEllipse(null, lensPen, new Point(rect.X + s * 0.34, rect.Y + s * 0.66), lr, lr);
        dc.DrawEllipse(null, lensPen, new Point(rect.X + s * 0.67, rect.Y + s * 0.50), lr, lr);
    }

    private static void DrawXiaomiBadge(DrawingContext dc, Rect bounds, double dpi)
    {
        var s = Math.Min(bounds.Width, bounds.Height) * 0.86;
        var rect = new Rect(bounds.X + (bounds.Width - s) / 2, bounds.Y + (bounds.Height - s) / 2, s, s);
        var orange = new SolidColorBrush(Color.FromRgb(255, 105, 0));
        dc.DrawRoundedRectangle(orange, null, rect, s * 0.32, s * 0.32);

        var ft = CreateFormattedText("mi", "Segoe UI", FontWeights.Bold, FontStyles.Normal, s * 0.50, Colors.White, dpi);
        dc.DrawText(ft, new Point(rect.X + (s - ft.Width) / 2, rect.Y + (s - ft.Height) / 2));
    }

    private static void DrawHuaweiBadge(DrawingContext dc, Rect bounds, Color primaryColor)
    {
        var s = Math.Min(bounds.Width, bounds.Height) * 0.86;
        var cx = bounds.X + bounds.Width / 2;
        var cy = bounds.Y + bounds.Height * 0.62;
        var brush = new SolidColorBrush(Color.FromRgb(207, 10, 44));
        for (int i = -3; i <= 3; i++)
        {
            var angle = (i * 22.0 - 90.0) * Math.PI / 180.0;
            var px = cx + Math.Cos(angle) * (s * 0.30);
            var py = cy + Math.Sin(angle) * (s * 0.30);
            dc.DrawEllipse(brush, null, new Point(px, py), s * 0.08, s * 0.14);
        }
    }

    private static void DrawWordmarkBadge(
        DrawingContext dc,
        Rect bounds,
        string text,
        string fontFamily,
        FontWeight weight,
        Color color,
        Color accentColor,
        bool hasDot,
        double dpi,
        bool italic = false)
    {
        var ft = CreateFormattedText(
            text,
            fontFamily,
            weight,
            italic ? FontStyles.Italic : FontStyles.Normal,
            bounds.Height * 0.54,
            color,
            dpi);

        var x = bounds.X + Math.Max(0, (bounds.Width - ft.Width) * 0.25);
        var y = bounds.Y + (bounds.Height - ft.Height) / 2;
        dc.DrawText(ft, new Point(x, y));

        if (hasDot)
        {
            var r = bounds.Height * 0.09;
            dc.DrawEllipse(new SolidColorBrush(accentColor), null, new Point(x + ft.Width + r * 1.8, y + ft.Height * 0.32), r, r);
        }
    }

    public static void DrawApertureIcon(DrawingContext dc, Rect bounds, Color primaryColor, Color accentColor)
    {
        var r = Math.Min(bounds.Width, bounds.Height) * 0.44;
        var center = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

        var outerPen = new Pen(new SolidColorBrush(primaryColor), Math.Max(1.4, r * 0.16));
        dc.DrawEllipse(null, outerPen, center, r, r);

        var bladePen = new Pen(new SolidColorBrush(primaryColor), Math.Max(1.0, r * 0.11));
        for (int i = 0; i < 6; i++)
        {
            double a1 = i * Math.PI / 3.0;
            double a2 = a1 + Math.PI / 2.2;
            var p1 = new Point(center.X + Math.Cos(a1) * r * 0.42, center.Y + Math.Sin(a1) * r * 0.42);
            var p2 = new Point(center.X + Math.Cos(a2) * r * 0.92, center.Y + Math.Sin(a2) * r * 0.92);
            dc.DrawLine(bladePen, p1, p2);
        }

        dc.DrawEllipse(new SolidColorBrush(accentColor), null, center, r * 0.22, r * 0.22);
    }

    private static FormattedText CreateFormattedText(
        string text,
        string fontFamily,
        FontWeight weight,
        FontStyle style,
        double fontSize,
        Color color,
        double dpi)
    {
        var tf = new Typeface(new FontFamily(fontFamily), style, weight, FontStretches.Normal);
        return new FormattedText(
            text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            tf,
            Math.Max(6, fontSize),
            new SolidColorBrush(color),
            dpi / 96.0);
    }
}
