using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using WaterMask.Models;

namespace WaterMask.Services;

public static class PhotoRenderer
{
    public static BitmapSource Render(
        BitmapSource source,
        ExifInfo exif,
        WatermarkConfig config,
        int maxTargetEdge = 0)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));

        // 1. Scale working source image if preview/maxTargetEdge is requested
        BitmapSource workingPhoto = source;
        int origW = source.PixelWidth;
        int origH = source.PixelHeight;

        if (maxTargetEdge > 0 && Math.Max(origW, origH) > maxTargetEdge)
        {
            double scale = (double)maxTargetEdge / Math.Max(origW, origH);
            var scaled = new TransformedBitmap(source, new ScaleTransform(scale, scale));
            if (scaled.CanFreeze) scaled.Freeze();
            workingPhoto = scaled;
        }

        double photoW = workingPhoto.PixelWidth;
        double photoH = workingPhoto.PixelHeight;
        double baseUnit = Math.Min(photoW, photoH);

        // 2. Compute frame geometry
        bool isFramed = config.Template is TemplateStyle.ClassicBottomBar
            or TemplateStyle.BlurCard
            or TemplateStyle.PolaroidVintage
            or TemplateStyle.DarkCinema;

        double pad = isFramed ? baseUnit * (config.BorderPaddingPercent / 100.0) : 0;
        double barH = isFramed ? baseUnit * (config.BottomBarHeightPercent / 100.0) : 0;

        double naturalCanvasW = photoW + 2 * pad;
        double naturalCanvasH = photoH + 2 * pad + barH;

        // 3. Apply Aspect Ratio if user selected 1:1 / 4:5 / 3:4 / 16:9
        double canvasW = naturalCanvasW;
        double canvasH = naturalCanvasH;
        double targetRatio = GetTargetAspectRatio(config.AspectRatio);
        if (targetRatio > 0)
        {
            double currentRatio = naturalCanvasW / naturalCanvasH;
            if (currentRatio < targetRatio)
                canvasW = naturalCanvasH * targetRatio;
            else
                canvasH = naturalCanvasW / targetRatio;
        }

        int outW = Math.Max(16, (int)Math.Round(canvasW));
        int outH = Math.Max(16, (int)Math.Round(canvasH));

        // Center the natural content rect inside the aspect canvas
        double contentOffsetX = (outW - naturalCanvasW) / 2.0;
        double contentOffsetY = (outH - naturalCanvasH) / 2.0;

        double photoX = contentOffsetX + pad;
        double photoY = isFramed && config.BarPosition == BorderBarPosition.Top
            ? contentOffsetY + pad + barH
            : contentOffsetY + pad;

        Rect photoRect = new(photoX, photoY, photoW, photoH);
        Rect barRect = isFramed
            ? (config.BarPosition == BorderBarPosition.Top
                ? new Rect(contentOffsetX + pad, contentOffsetY + pad * 0.65, photoW, barH + pad * 0.35)
                : new Rect(contentOffsetX + pad, photoRect.Bottom, photoW, barH + pad * 0.65))
            : new Rect(0, 0, outW, outH);

        // 4. Build ContainerVisual tree (allows independent BlurEffect & DropShadowEffect without blurring text!)
        var root = new ContainerVisual();
        RenderOptions.SetBitmapScalingMode(root, BitmapScalingMode.HighQuality);

        // Layer 1: Background (Solid or Blurred Cover Photo)
        var bgVisual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(bgVisual, BitmapScalingMode.HighQuality);
        using (var dc = bgVisual.RenderOpen())
        {
            if (config.Template == TemplateStyle.BlurCard)
            {
                // Draw scaled cover photo for background blur
                double coverScale = Math.Max(outW / photoW, outH / photoH) * 1.15;
                double bw = photoW * coverScale;
                double bh = photoH * coverScale;
                double bx = (outW - bw) / 2.0;
                double by = (outH - bh) / 2.0;
                dc.DrawImage(workingPhoto, new Rect(bx, by, bw, bh));
            }
            else
            {
                var bgColor = ParseColor(config.BackgroundColor, Colors.White);
                dc.DrawRectangle(new SolidColorBrush(bgColor), null, new Rect(0, 0, outW, outH));
            }
        }
        if (config.Template == TemplateStyle.BlurCard && config.BlurRadius > 0.5)
        {
            double scaledBlur = Math.Max(1.0, config.BlurRadius * (baseUnit / 1000.0) * 1.2);
            bgVisual.Effect = new BlurEffect { Radius = Math.Min(120, scaledBlur), RenderingBias = RenderingBias.Quality };
        }
        root.Children.Add(bgVisual);

        // Optional dim/tint over blurred background so white/light text always stays readable
        if (config.Template == TemplateStyle.BlurCard && config.BlurDimAmount > 0)
        {
            var dimVisual = new DrawingVisual();
            using var dc = dimVisual.RenderOpen();
            byte alpha = (byte)Math.Clamp(config.BlurDimAmount * 255.0, 0, 230);
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(alpha, 10, 12, 18)), null, new Rect(0, 0, outW, outH));
            root.Children.Add(dimVisual);
        }

        // Layer 2: Photo Card (with optional rounded corners + drop shadow)
        double cornerR = config.CornerRadius * (baseUnit / 1000.0);
        if (config.ShadowIntensity > 0.01 && isFramed)
        {
            var shadowVisual = new DrawingVisual();
            using (var dc = shadowVisual.RenderOpen())
            {
                var shadowFill = new SolidColorBrush(Color.FromArgb(220, 0, 0, 0));
                if (cornerR > 0.5)
                    dc.DrawRoundedRectangle(shadowFill, null, photoRect, cornerR, cornerR);
                else
                    dc.DrawRectangle(shadowFill, null, photoRect);
            }
            shadowVisual.Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = Math.Max(4, baseUnit * 0.045 * config.ShadowIntensity),
                ShadowDepth = Math.Max(1, baseUnit * 0.014 * config.ShadowIntensity),
                Direction = 270,
                Opacity = Math.Clamp(config.ShadowIntensity * 0.85, 0.05, 0.90)
            };
            root.Children.Add(shadowVisual);
        }

        var photoVisual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(photoVisual, BitmapScalingMode.HighQuality);
        using (var dc = photoVisual.RenderOpen())
        {
            if (cornerR > 0.5)
            {
                dc.PushClip(new RectangleGeometry(photoRect, cornerR, cornerR));
                dc.DrawImage(workingPhoto, photoRect);
                dc.Pop();
            }
            else
            {
                dc.DrawImage(workingPhoto, photoRect);
            }

            // Subtle hairline border for Polaroid & DarkCinema frames
            if (config.Template == TemplateStyle.PolaroidVintage)
            {
                var hairline = new Pen(new SolidColorBrush(Color.FromArgb(28, 0, 0, 0)), Math.Max(1.0, baseUnit * 0.0015));
                dc.DrawRoundedRectangle(null, hairline, photoRect, cornerR, cornerR);
            }
            else if (config.Template == TemplateStyle.DarkCinema)
            {
                var keyline = new Pen(new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)), Math.Max(1.0, baseUnit * 0.0018));
                dc.DrawRoundedRectangle(null, keyline, photoRect, cornerR, cornerR);
            }
        }
        root.Children.Add(photoVisual);

        // Layer 3: Watermark & EXIF Typography Overlay
        var wmVisual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(wmVisual, BitmapScalingMode.HighQuality);
        using (var dc = wmVisual.RenderOpen())
        {
            dc.PushOpacity(Math.Clamp(config.WatermarkOpacity, 0.05, 1.0));
            switch (config.Template)
            {
                case TemplateStyle.PolaroidVintage:
                    DrawPolaroidMetadata(dc, barRect, baseUnit, exif, config);
                    break;
                case TemplateStyle.InnerOverlay:
                    DrawInnerOverlayMetadata(dc, photoRect, baseUnit, exif, config);
                    break;
                case TemplateStyle.RetroStamp:
                    DrawRetroStampMetadata(dc, photoRect, baseUnit, exif, config);
                    break;
                default:
                    DrawFramedBarMetadata(dc, barRect, baseUnit, exif, config);
                    break;
            }
            dc.Pop();
        }
        root.Children.Add(wmVisual);

        // 5. Render to Pbgra32 RenderTargetBitmap
        var rtb = new RenderTargetBitmap(outW, outH, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(root);
        if (rtb.CanFreeze) rtb.Freeze();
        return rtb;
    }

    public static void SaveToFile(BitmapSource rendered, string outputPath, bool asPng, int jpegQuality)
    {
        var dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        BitmapEncoder encoder;
        if (asPng)
        {
            encoder = new PngBitmapEncoder();
        }
        else
        {
            encoder = new JpegBitmapEncoder
            {
                QualityLevel = Math.Clamp(jpegQuality, 50, 100)
            };
        }

        encoder.Frames.Add(BitmapFrame.Create(rendered));
        using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
        encoder.Save(fs);
    }

    private static void DrawFramedBarMetadata(
        DrawingContext dc,
        Rect barRect,
        double baseUnit,
        ExifInfo exif,
        WatermarkConfig config)
    {
        var primaryColor = ParseColor(config.PrimaryTextColor, Color.FromRgb(20, 23, 31));
        var secondaryColor = ParseColor(config.SecondaryTextColor, Color.FromRgb(100, 116, 139));
        var accentColor = ParseColor(config.AccentColor, Color.FromRgb(217, 119, 6));

        double scale = config.FontScale;
        double barBase = Math.Min(barRect.Height, baseUnit * 0.16);
        double primarySize = Math.Max(8, barBase * 0.25 * scale);
        double secondarySize = Math.Max(7, barBase * 0.18 * scale);

        double shiftX = barRect.Width * (config.OffsetXPercent / 100.0);
        double shiftY = barRect.Height * (config.OffsetYPercent / 100.0);
        double contentH = Math.Max(primarySize + secondarySize * 1.4, barBase * 0.62);
        double centerY = barRect.Y + barRect.Height * 0.5 + shiftY;

        // Prepare texts
        string leftPrimary = config.ShowCameraName ? exif.FormatPattern(config.PrimaryFormat) : string.Empty;
        string leftSecondary = config.ShowLensName ? exif.FormatPattern(config.SecondaryFormat) : string.Empty;
        if (string.IsNullOrWhiteSpace(leftPrimary) && !string.IsNullOrWhiteSpace(config.CustomSignature))
            leftPrimary = config.CustomSignature;

        string rightPrimary = config.ShowExposureParams ? exif.FormatPattern(config.ParamsFormat) : string.Empty;
        string rightSecondary = BuildRightSubline(exif, config);

        // Left block (aligned flush with photo left edge)
        double leftCursorX = barRect.X + shiftX;
        var ftLeft1 = string.IsNullOrEmpty(leftPrimary)
            ? null
            : CreateText(leftPrimary, config.FontFamily, config.BoldPrimary ? FontWeights.Bold : FontWeights.SemiBold, primarySize, primaryColor);
        var ftLeft2 = string.IsNullOrEmpty(leftSecondary)
            ? null
            : CreateText(leftSecondary, config.FontFamily, FontWeights.Normal, secondarySize, secondaryColor);

        double leftTextH = (ftLeft1?.Height ?? 0) + (ftLeft2 != null ? ftLeft2.Height + secondarySize * 0.15 : 0);
        double leftTopY = centerY - leftTextH / 2.0;

        if (ftLeft1 != null)
        {
            dc.DrawText(ftLeft1, new Point(leftCursorX, leftTopY));
            if (ftLeft2 != null)
                dc.DrawText(ftLeft2, new Point(leftCursorX, leftTopY + ftLeft1.Height + secondarySize * 0.15));
        }
        else if (ftLeft2 != null)
        {
            dc.DrawText(ftLeft2, new Point(leftCursorX, centerY - ftLeft2.Height / 2.0));
        }

        // Right block (aligned flush with photo right edge)
        double rightEdgeX = barRect.Right + shiftX;

        var ftRight1 = string.IsNullOrEmpty(rightPrimary)
            ? null
            : CreateText(rightPrimary, config.FontFamily, config.BoldPrimary ? FontWeights.Bold : FontWeights.SemiBold, primarySize, primaryColor);
        var ftRight2 = string.IsNullOrEmpty(rightSecondary)
            ? null
            : CreateText(rightSecondary, config.FontFamily, FontWeights.Normal, secondarySize, secondaryColor);

        double rightTextW = Math.Max(ftRight1?.Width ?? 0, ftRight2?.Width ?? 0);
        double rightTextH = (ftRight1?.Height ?? 0) + (ftRight2 != null ? ftRight2.Height + secondarySize * 0.15 : 0);
        double rightTextStartX = rightEdgeX - rightTextW;
        double rightTopY = centerY - rightTextH / 2.0;

        if (ftRight1 != null)
        {
            dc.DrawText(ftRight1, new Point(rightTextStartX, rightTopY));
            if (ftRight2 != null)
                dc.DrawText(ftRight2, new Point(rightTextStartX, rightTopY + ftRight1.Height + secondarySize * 0.15));
        }
        else if (ftRight2 != null)
        {
            dc.DrawText(ftRight2, new Point(rightTextStartX, centerY - ftRight2.Height / 2.0));
        }

        // Brand logo & divider sitting cleanly to the left of right-side EXIF params
        double cursorFromRight = rightTextStartX;
        bool hasRightText = ftRight1 != null || ftRight2 != null;

        if (config.ShowDivider && hasRightText && config.ShowBrandLogo)
        {
            double gap = Math.Max(8, barBase * 0.22);
            double divX = cursorFromRight - gap;
            double divH = Math.Max(contentH * 0.65, Math.Max(leftTextH, rightTextH) * 0.85);
            var divPen = new Pen(new SolidColorBrush(Color.FromArgb(95, secondaryColor.R, secondaryColor.G, secondaryColor.B)), Math.Max(1.2, baseUnit * 0.002));
            dc.DrawLine(divPen, new Point(divX, centerY - divH / 2.0), new Point(divX, centerY + divH / 2.0));
            cursorFromRight = divX - gap;
        }
        else if (hasRightText)
        {
            cursorFromRight -= Math.Max(8, barBase * 0.22);
        }

        if (config.ShowBrandLogo)
        {
            string brand = ResolveBrand(exif, config);
            double logoH = Math.Max(12, barBase * 0.42 * config.LogoScale);
            double logoW = BrandLogoProvider.MeasureLogoWidth(brand, logoH, config.CustomLogoPath);
            if (logoW > 0)
            {
                var logoRect = new Rect(cursorFromRight - logoW, centerY - logoH / 2.0, logoW, logoH);
                BrandLogoProvider.DrawLogo(dc, brand, logoRect, primaryColor, accentColor, 96.0, config.CustomLogoPath);
            }
        }
    }

    private static void DrawPolaroidMetadata(
        DrawingContext dc,
        Rect barRect,
        double baseUnit,
        ExifInfo exif,
        WatermarkConfig config)
    {
        var primaryColor = ParseColor(config.PrimaryTextColor, Color.FromRgb(31, 36, 45));
        var secondaryColor = ParseColor(config.SecondaryTextColor, Color.FromRgb(120, 113, 108));
        var accentColor = ParseColor(config.AccentColor, Color.FromRgb(180, 83, 9));

        double scale = config.FontScale;
        double barBase = Math.Min(barRect.Height, baseUnit * 0.18);
        double primarySize = Math.Max(8, barBase * 0.21 * scale);
        double secondarySize = Math.Max(7, barBase * 0.155 * scale);

        double shiftX = barRect.Width * (config.OffsetXPercent / 100.0);
        double shiftY = barRect.Height * (config.OffsetYPercent / 100.0);
        double cx = barRect.X + barRect.Width / 2.0 + shiftX;
        double cy = barRect.Y + barRect.Height / 2.0 + shiftY;

        string line1 = config.ShowExposureParams ? exif.FormatPattern(config.ParamsFormat) : string.Empty;
        if (string.IsNullOrWhiteSpace(line1) && config.ShowCameraName)
            line1 = exif.FormatPattern(config.PrimaryFormat);

        var line2Parts = new List<string>();
        if (config.ShowCameraName && !string.IsNullOrWhiteSpace(exif.DisplayCamera) && line1 != exif.DisplayCamera)
            line2Parts.Add(exif.DisplayCamera);
        if (config.ShowLensName && !string.IsNullOrWhiteSpace(exif.LensModel))
            line2Parts.Add(exif.LensModel);
        if (config.ShowDateTaken && !string.IsNullOrWhiteSpace(exif.DateTaken))
            line2Parts.Add(exif.DateTaken);
        if (!string.IsNullOrWhiteSpace(config.CustomSignature))
            line2Parts.Add(config.CustomSignature.Trim());

        string line2 = string.Join("  ·  ", line2Parts);

        var ft1 = string.IsNullOrEmpty(line1)
            ? null
            : CreateText(line1, config.FontFamily, config.BoldPrimary ? FontWeights.Bold : FontWeights.SemiBold, primarySize, primaryColor);
        var ft2 = string.IsNullOrEmpty(line2)
            ? null
            : CreateText(line2, config.FontFamily, FontWeights.Normal, secondarySize, secondaryColor);

        double logoH = config.ShowBrandLogo ? Math.Max(10, barBase * 0.28 * config.LogoScale) : 0;
        double logoW = config.ShowBrandLogo ? BrandLogoProvider.MeasureLogoWidth(ResolveBrand(exif, config), logoH, config.CustomLogoPath) : 0;
        double totalH = (logoW > 0 ? logoH + secondarySize * 0.45 : 0)
            + (ft1?.Height ?? 0)
            + (ft2 != null ? ft2.Height + secondarySize * 0.25 : 0);

        double y = cy - totalH / 2.0;
        if (logoW > 0)
        {
            var logoRect = new Rect(cx - logoW / 2.0, y, logoW, logoH);
            BrandLogoProvider.DrawLogo(dc, ResolveBrand(exif, config), logoRect, primaryColor, accentColor, 96.0, config.CustomLogoPath);
            y += logoH + secondarySize * 0.45;
        }
        if (ft1 != null)
        {
            dc.DrawText(ft1, new Point(cx - ft1.Width / 2.0, y));
            y += ft1.Height + secondarySize * 0.25;
        }
        if (ft2 != null)
        {
            dc.DrawText(ft2, new Point(cx - ft2.Width / 2.0, y));
        }
    }

    private static void DrawInnerOverlayMetadata(
        DrawingContext dc,
        Rect photoRect,
        double baseUnit,
        ExifInfo exif,
        WatermarkConfig config)
    {
        var primaryColor = ParseColor(config.PrimaryTextColor, Colors.White);
        var secondaryColor = ParseColor(config.SecondaryTextColor, Color.FromRgb(226, 232, 240));
        var accentColor = ParseColor(config.AccentColor, Color.FromRgb(245, 158, 11));

        double scale = config.FontScale;
        double primarySize = Math.Max(10, baseUnit * 0.027 * scale);
        double secondarySize = Math.Max(8, baseUnit * 0.019 * scale);

        var line1Parts = new List<string>();
        if (config.ShowCameraName && !string.IsNullOrWhiteSpace(exif.FormatPattern(config.PrimaryFormat)))
            line1Parts.Add(exif.FormatPattern(config.PrimaryFormat));
        if (config.ShowExposureParams && !string.IsNullOrWhiteSpace(exif.FormatPattern(config.ParamsFormat)))
            line1Parts.Add(exif.FormatPattern(config.ParamsFormat));

        string line1 = string.Join("   |   ", line1Parts);

        var line2Parts = new List<string>();
        if (config.ShowLensName && !string.IsNullOrWhiteSpace(exif.FormatPattern(config.SecondaryFormat)))
            line2Parts.Add(exif.FormatPattern(config.SecondaryFormat));
        if (config.ShowDateTaken && !string.IsNullOrWhiteSpace(exif.DateTaken))
            line2Parts.Add(exif.DateTaken);
        if (!string.IsNullOrWhiteSpace(config.CustomSignature))
            line2Parts.Add(config.CustomSignature.Trim());

        string line2 = string.Join("  ·  ", line2Parts);

        if (string.IsNullOrEmpty(line1) && string.IsNullOrEmpty(line2) && !config.ShowBrandLogo)
            return;

        var ft1 = string.IsNullOrEmpty(line1)
            ? null
            : CreateText(line1, config.FontFamily, config.BoldPrimary ? FontWeights.Bold : FontWeights.SemiBold, primarySize, primaryColor);
        var ft2 = string.IsNullOrEmpty(line2)
            ? null
            : CreateText(line2, config.FontFamily, FontWeights.Normal, secondarySize, secondaryColor);

        string brand = ResolveBrand(exif, config);
        double logoH = config.ShowBrandLogo ? Math.Max(12, baseUnit * 0.042 * config.LogoScale) : 0;
        double logoW = config.ShowBrandLogo ? BrandLogoProvider.MeasureLogoWidth(brand, logoH, config.CustomLogoPath) : 0;
        double logoGap = logoW > 0 ? Math.Max(8, baseUnit * 0.014) : 0;

        double textW = Math.Max(ft1?.Width ?? 0, ft2?.Width ?? 0);
        double textH = (ft1?.Height ?? 0) + (ft2 != null ? ft2.Height + secondarySize * 0.15 : 0);

        double padX = config.InnerPillBackdrop ? Math.Max(10, baseUnit * 0.022) : 0;
        double padY = config.InnerPillBackdrop ? Math.Max(6, baseUnit * 0.014) : 0;

        double boxW = logoW + logoGap + textW + padX * 2;
        double boxH = Math.Max(logoH, textH) + padY * 2;

        double margin = baseUnit * 0.035;
        Rect boxRect = ComputeAnchoredRect(photoRect, boxW, boxH, margin, config.Anchor, config.OffsetXPercent, config.OffsetYPercent);

        if (config.InnerPillBackdrop)
        {
            var pillBg = new SolidColorBrush(Color.FromArgb(145, 12, 15, 22));
            var pillPen = new Pen(new SolidColorBrush(Color.FromArgb(55, 255, 255, 255)), Math.Max(1.0, baseUnit * 0.0014));
            dc.DrawRoundedRectangle(pillBg, pillPen, boxRect, boxH * 0.24, boxH * 0.24);
        }

        double contentX = boxRect.X + padX;
        double contentCenterY = boxRect.Y + boxRect.Height / 2.0;

        if (logoW > 0)
        {
            var logoRect = new Rect(contentX, contentCenterY - logoH / 2.0, logoW, logoH);
            BrandLogoProvider.DrawLogo(dc, brand, logoRect, primaryColor, accentColor, 96.0, config.CustomLogoPath);
            contentX += logoW + logoGap;
        }

        double textTopY = contentCenterY - textH / 2.0;
        if (config.InnerTextShadow && !config.InnerPillBackdrop)
        {
            double shadowOff = Math.Max(1.0, primarySize * 0.07);
            var shadowColor = Color.FromArgb(180, 0, 0, 0);
            if (ft1 != null)
            {
                var s1 = CreateText(line1, config.FontFamily, config.BoldPrimary ? FontWeights.Bold : FontWeights.SemiBold, primarySize, shadowColor);
                dc.DrawText(s1, new Point(contentX + shadowOff, textTopY + shadowOff));
            }
            if (ft2 != null)
            {
                var s2 = CreateText(line2, config.FontFamily, FontWeights.Normal, secondarySize, shadowColor);
                dc.DrawText(s2, new Point(contentX + shadowOff, textTopY + (ft1?.Height ?? 0) + secondarySize * 0.15 + shadowOff));
            }
        }

        if (ft1 != null)
        {
            dc.DrawText(ft1, new Point(contentX, textTopY));
            if (ft2 != null)
                dc.DrawText(ft2, new Point(contentX, textTopY + ft1.Height + secondarySize * 0.15));
        }
        else if (ft2 != null)
        {
            dc.DrawText(ft2, new Point(contentX, contentCenterY - ft2.Height / 2.0));
        }
    }

    private static void DrawRetroStampMetadata(
        DrawingContext dc,
        Rect photoRect,
        double baseUnit,
        ExifInfo exif,
        WatermarkConfig config)
    {
        var primaryColor = ParseColor(config.PrimaryTextColor, Color.FromRgb(255, 140, 26));
        var secondaryColor = ParseColor(config.SecondaryTextColor, Color.FromRgb(253, 186, 116));

        double scale = config.FontScale;
        double mainSize = Math.Max(10, baseUnit * 0.028 * scale);
        double subSize = Math.Max(8, baseUnit * 0.019 * scale);

        string stampFont = string.IsNullOrWhiteSpace(config.FontFamily) || config.FontFamily == "Segoe UI"
            ? "Consolas"
            : config.FontFamily;

        string line1 = config.ShowExposureParams ? exif.FormatPattern(config.ParamsFormat) : exif.DateTaken;
        if (string.IsNullOrWhiteSpace(line1))
            line1 = string.IsNullOrWhiteSpace(exif.DateTaken) ? exif.DisplayCamera : exif.DateTaken;

        string line2 = string.Empty;
        if (config.ShowCameraName && !string.IsNullOrWhiteSpace(exif.DisplayCamera))
            line2 = exif.DisplayCamera;
        if (!string.IsNullOrWhiteSpace(config.CustomSignature))
            line2 = string.IsNullOrEmpty(line2) ? config.CustomSignature : $"{line2}  {config.CustomSignature}";

        var ft1 = string.IsNullOrEmpty(line1) ? null : CreateText(line1, stampFont, FontWeights.Bold, mainSize, primaryColor);
        var ft2 = string.IsNullOrEmpty(line2) ? null : CreateText(line2, stampFont, FontWeights.SemiBold, subSize, secondaryColor);

        double boxW = Math.Max(ft1?.Width ?? 0, ft2?.Width ?? 0);
        double boxH = (ft1?.Height ?? 0) + (ft2 != null ? ft2.Height + subSize * 0.15 : 0);
        if (boxW <= 0 || boxH <= 0) return;

        double margin = baseUnit * 0.04;
        Rect boxRect = ComputeAnchoredRect(photoRect, boxW, boxH, margin, config.Anchor, config.OffsetXPercent, config.OffsetYPercent);

        // Warm LCD glow + dark drop shadow
        double off = Math.Max(1.0, mainSize * 0.06);
        if (ft1 != null)
        {
            if (config.InnerTextShadow)
            {
                var sh1 = CreateText(line1, stampFont, FontWeights.Bold, mainSize, Color.FromArgb(180, 0, 0, 0));
                dc.DrawText(sh1, new Point(boxRect.X + off, boxRect.Y + off));
            }
            dc.DrawText(ft1, new Point(boxRect.X, boxRect.Y));
        }

        if (ft2 != null)
        {
            double y2 = boxRect.Y + (ft1 != null ? ft1.Height + subSize * 0.15 : 0);
            if (config.InnerTextShadow)
            {
                var sh2 = CreateText(line2, stampFont, FontWeights.SemiBold, subSize, Color.FromArgb(180, 0, 0, 0));
                dc.DrawText(sh2, new Point(boxRect.X + off, y2 + off));
            }
            dc.DrawText(ft2, new Point(boxRect.X, y2));
        }
    }

    private static Rect ComputeAnchoredRect(
        Rect area,
        double boxW,
        double boxH,
        double margin,
        WatermarkAnchor anchor,
        double offsetXPercent,
        double offsetYPercent)
    {
        double x = anchor switch
        {
            WatermarkAnchor.TopLeft or WatermarkAnchor.MiddleLeft or WatermarkAnchor.BottomLeft => area.X + margin,
            WatermarkAnchor.TopCenter or WatermarkAnchor.Center or WatermarkAnchor.BottomCenter => area.X + (area.Width - boxW) / 2.0,
            _ => area.Right - margin - boxW
        };

        double y = anchor switch
        {
            WatermarkAnchor.TopLeft or WatermarkAnchor.TopCenter or WatermarkAnchor.TopRight => area.Y + margin,
            WatermarkAnchor.MiddleLeft or WatermarkAnchor.Center or WatermarkAnchor.MiddleRight => area.Y + (area.Height - boxH) / 2.0,
            _ => area.Bottom - margin - boxH
        };

        x += area.Width * (offsetXPercent / 100.0);
        y += area.Height * (offsetYPercent / 100.0);

        return new Rect(x, y, boxW, boxH);
    }

    private static string BuildRightSubline(ExifInfo exif, WatermarkConfig config)
    {
        var parts = new List<string>(2);
        if (config.ShowDateTaken && !string.IsNullOrWhiteSpace(exif.DateTaken))
            parts.Add(exif.DateTaken.Trim());
        if (!string.IsNullOrWhiteSpace(config.CustomSignature))
            parts.Add(config.CustomSignature.Trim());
        return string.Join("  ·  ", parts);
    }

    private static string ResolveBrand(ExifInfo exif, WatermarkConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.BrandLogoOverride) ||
            config.BrandLogoOverride.Equals("Auto", StringComparison.OrdinalIgnoreCase))
        {
            return exif.DetectedBrand;
        }
        return config.BrandLogoOverride;
    }

    private static FormattedText CreateText(string text, string fontFamily, FontWeight weight, double size, Color color)
    {
        var tf = new Typeface(new FontFamily(string.IsNullOrWhiteSpace(fontFamily) ? "Segoe UI" : fontFamily), FontStyles.Normal, weight, FontStretches.Normal);
        return new FormattedText(
            text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            tf,
            Math.Max(6, size),
            new SolidColorBrush(color),
            1.0);
    }

    private static double GetTargetAspectRatio(CanvasAspectRatio aspect) => aspect switch
    {
        CanvasAspectRatio.Square1x1 => 1.0,
        CanvasAspectRatio.Portrait4x5 => 4.0 / 5.0,
        CanvasAspectRatio.Portrait3x4 => 3.0 / 4.0,
        CanvasAspectRatio.Landscape16x9 => 16.0 / 9.0,
        _ => 0.0
    };

    public static Color ParseColor(string? hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        try
        {
            var converted = ColorConverter.ConvertFromString(hex.Trim());
            if (converted is Color c) return c;
        }
        catch
        {
            // Ignore malformed color string
        }
        return fallback;
    }
}
