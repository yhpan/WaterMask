using System.Globalization;

namespace WaterMask.Models;

public sealed class ExifInfo
{
    public string Make { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string LensModel { get; set; } = string.Empty;
    public string FocalLength { get; set; } = string.Empty;
    public string FocalLength35mm { get; set; } = string.Empty;
    public string Aperture { get; set; } = string.Empty;
    public string ShutterSpeed { get; set; } = string.Empty;
    public string Iso { get; set; } = string.Empty;
    public string DateTaken { get; set; } = string.Empty;
    public string CustomText { get; set; } = string.Empty;
    public int Orientation { get; set; } = 1;
    public int PixelWidth { get; set; }
    public int PixelHeight { get; set; }
    public bool HasExif { get; set; }

    public string DisplayCamera
    {
        get
        {
            var make = Make.Trim();
            var model = Model.Trim();
            if (string.IsNullOrEmpty(make)) return model;
            if (string.IsNullOrEmpty(model)) return make;
            if (model.StartsWith(make, StringComparison.OrdinalIgnoreCase))
                return model;
            // Handle cases like "NIKON CORPORATION" + "NIKON Z 8"
            var firstMakeWord = make.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
            if (model.StartsWith(firstMakeWord, StringComparison.OrdinalIgnoreCase))
                return model;
            return $"{make} {model}";
        }
    }

    public string DetectedBrand
    {
        get
        {
            var combined = $"{Make} {Model}".ToUpperInvariant();
            if (combined.Contains("SONY")) return "Sony";
            if (combined.Contains("CANON")) return "Canon";
            if (combined.Contains("NIKON")) return "Nikon";
            if (combined.Contains("FUJI")) return "Fujifilm";
            if (combined.Contains("LEICA")) return "Leica";
            if (combined.Contains("HASSELBLAD")) return "Hasselblad";
            if (combined.Contains("APPLE") || combined.Contains("IPHONE")) return "Apple";
            if (combined.Contains("PANASONIC") || combined.Contains("LUMIX") || combined.Contains("DC-")) return "Lumix";
            if (combined.Contains("OLYMPUS") || combined.Contains("OM DIGITAL") || combined.Contains("OM-")) return "Olympus";
            if (combined.Contains("XIAOMI") || combined.Contains("REDMI")) return "Xiaomi";
            if (combined.Contains("DJI")) return "DJI";
            if (combined.Contains("RICOH") || combined.Contains("GR ")) return "Ricoh";
            if (combined.Contains("SIGMA")) return "Sigma";
            if (combined.Contains("PENTAX")) return "Pentax";
            if (combined.Contains("HUAWEI")) return "Huawei";
            if (combined.Contains("OPPO")) return "OPPO";
            if (combined.Contains("VIVO")) return "vivo";
            return "Generic";
        }
    }

    public string SummaryLine
    {
        get
        {
            var parts = new List<string>(4);
            if (!string.IsNullOrWhiteSpace(FocalLength)) parts.Add(FocalLength.Trim());
            if (!string.IsNullOrWhiteSpace(Aperture)) parts.Add(Aperture.Trim());
            if (!string.IsNullOrWhiteSpace(ShutterSpeed)) parts.Add(ShutterSpeed.Trim());
            if (!string.IsNullOrWhiteSpace(Iso))
            {
                var iso = Iso.Trim();
                parts.Add(iso.StartsWith("ISO", StringComparison.OrdinalIgnoreCase) ? iso : $"ISO {iso}");
            }
            return string.Join("  ", parts);
        }
    }

    public string FormatPattern(string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
            return SummaryLine;

        var isoClean = Iso.Trim();
        if (isoClean.StartsWith("ISO", StringComparison.OrdinalIgnoreCase))
            isoClean = isoClean[3..].Trim();

        var isoFormatted = string.IsNullOrEmpty(isoClean) ? string.Empty : $"ISO {isoClean}";
        var dateOnly = DateTaken.Length >= 10 ? DateTaken[..10] : DateTaken;
        var timeOnly = DateTaken.Length >= 16 ? DateTaken[11..] : string.Empty;

        var result = pattern
            .Replace("{Make}", Make.Trim(), StringComparison.OrdinalIgnoreCase)
            .Replace("{Model}", Model.Trim(), StringComparison.OrdinalIgnoreCase)
            .Replace("{Camera}", DisplayCamera, StringComparison.OrdinalIgnoreCase)
            .Replace("{Lens}", LensModel.Trim(), StringComparison.OrdinalIgnoreCase)
            .Replace("{Focal}", FocalLength.Trim(), StringComparison.OrdinalIgnoreCase)
            .Replace("{Focal35}", FocalLength35mm.Trim(), StringComparison.OrdinalIgnoreCase)
            .Replace("{Aperture}", Aperture.Trim(), StringComparison.OrdinalIgnoreCase)
            .Replace("{Shutter}", ShutterSpeed.Trim(), StringComparison.OrdinalIgnoreCase)
            .Replace("{ISO}", isoFormatted, StringComparison.OrdinalIgnoreCase)
            .Replace("{ISOVal}", isoClean, StringComparison.OrdinalIgnoreCase)
            .Replace("{Date}", dateOnly, StringComparison.OrdinalIgnoreCase)
            .Replace("{Time}", timeOnly, StringComparison.OrdinalIgnoreCase)
            .Replace("{DateTime}", DateTaken.Trim(), StringComparison.OrdinalIgnoreCase)
            .Replace("{Custom}", CustomText.Trim(), StringComparison.OrdinalIgnoreCase);

        // Clean up extra separators when some EXIF tokens are missing
        while (result.Contains("  |  | "))
            result = result.Replace("  |  | ", "  | ");
        return result.Trim(' ', '|', '·', '-');
    }

    public ExifInfo Clone() => new()
    {
        Make = Make,
        Model = Model,
        LensModel = LensModel,
        FocalLength = FocalLength,
        FocalLength35mm = FocalLength35mm,
        Aperture = Aperture,
        ShutterSpeed = ShutterSpeed,
        Iso = Iso,
        DateTaken = DateTaken,
        CustomText = CustomText,
        Orientation = Orientation,
        PixelWidth = PixelWidth,
        PixelHeight = PixelHeight,
        HasExif = HasExif
    };

    public static string FormatShutterValue(double seconds)
    {
        if (seconds <= 0) return string.Empty;
        if (seconds >= 0.995)
        {
            var rounded = Math.Round(seconds, 1);
            return Math.Abs(rounded - Math.Round(rounded)) < 0.01
                ? $"{(int)Math.Round(rounded)}s"
                : $"{rounded.ToString("0.0", CultureInfo.InvariantCulture)}s";
        }
        if (seconds >= 0.3)
        {
            var rounded = Math.Round(seconds, 1);
            return $"{rounded.ToString("0.0", CultureInfo.InvariantCulture)}s";
        }
        var denom = Math.Round(1.0 / seconds);
        if (denom < 1) denom = 1;
        return $"1/{(int)denom}s";
    }

    public static string FormatApertureValue(double fNumber)
    {
        if (fNumber <= 0) return string.Empty;
        var rounded = Math.Round(fNumber, 1);
        return Math.Abs(rounded - Math.Round(rounded)) < 0.01
            ? $"f/{(int)Math.Round(rounded)}"
            : $"f/{rounded.ToString("0.0", CultureInfo.InvariantCulture)}";
    }

    public static string FormatFocalValue(double focalMm)
    {
        if (focalMm <= 0) return string.Empty;
        var rounded = Math.Round(focalMm, 1);
        return Math.Abs(rounded - Math.Round(rounded)) < 0.05
            ? $"{(int)Math.Round(rounded)}mm"
            : $"{rounded.ToString("0.0", CultureInfo.InvariantCulture)}mm";
    }
}
