using System.Globalization;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WaterMask.Models;

namespace WaterMask.Services;

public static class ExifReader
{
    public static (BitmapSource Image, ExifInfo Exif) LoadImageAndExif(string filePath)
    {
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var decoder = BitmapDecoder.Create(
            fs,
            BitmapCreateOptions.IgnoreColorProfile,
            BitmapCacheOption.OnLoad);

        var frame = decoder.Frames[0];
        var exif = ExtractExif(frame.Metadata as BitmapMetadata);

        BitmapSource oriented = ApplyOrientation(frame, exif.Orientation);
        if (oriented.CanFreeze) oriented.Freeze();

        exif.PixelWidth = oriented.PixelWidth;
        exif.PixelHeight = oriented.PixelHeight;
        return (oriented, exif);
    }

    public static BitmapSource LoadThumbnail(string filePath, int decodePixelWidth = 160)
    {
        // Fast orientation-aware thumbnail
        int orientation = 1;
        try
        {
            using var fsMeta = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var decoder = BitmapDecoder.Create(fsMeta, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            if (decoder.Frames[0].Metadata is BitmapMetadata meta)
            {
                orientation = ReadOrientation(meta);
            }
        }
        catch
        {
            // Ignore metadata errors for thumbnails
        }

        var bi = new BitmapImage();
        bi.BeginInit();
        bi.UriSource = new Uri(filePath, UriKind.Absolute);
        bi.DecodePixelWidth = decodePixelWidth;
        bi.CacheOption = BitmapCacheOption.OnLoad;
        bi.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        bi.EndInit();
        if (bi.CanFreeze) bi.Freeze();

        var result = ApplyOrientation(bi, orientation);
        if (result.CanFreeze) result.Freeze();
        return result;
    }

    public static ExifInfo ReadExifOnly(string filePath)
    {
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var decoder = BitmapDecoder.Create(fs, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        var frame = decoder.Frames[0];
        var exif = ExtractExif(frame.Metadata as BitmapMetadata);
        exif.PixelWidth = frame.PixelWidth;
        exif.PixelHeight = frame.PixelHeight;
        return exif;
    }

    private static ExifInfo ExtractExif(BitmapMetadata? meta)
    {
        var exif = new ExifInfo();
        if (meta == null) return exif;

        // 1. Camera Make & Model
        exif.Make = CleanString(QueryString(meta, "System.Photo.CameraManufacturer", "/app1/ifd/{ushort=271}", "/ifd/{ushort=271}"));
        exif.Model = CleanString(QueryString(meta, "System.Photo.CameraModel", "/app1/ifd/{ushort=272}", "/ifd/{ushort=272}"));
        if (string.IsNullOrEmpty(exif.Make))
            exif.Make = CleanString(meta.CameraManufacturer);
        if (string.IsNullOrEmpty(exif.Model))
            exif.Model = CleanString(meta.CameraModel);

        // 2. Lens Model
        exif.LensModel = CleanString(QueryString(
            meta,
            "System.Photo.LensModel",
            "/app1/ifd/exif/{ushort=42036}",
            "/app1/ifd/{ushort=42036}",
            "/ifd/exif/{ushort=42036}",
            "/ifd/{ushort=42036}",
            "/xmp/aux:Lens",
            "/xmp/exifEX:LensModel"));

        // 3. Focal Length
        var focal = QueryDouble(meta, "System.Photo.FocalLength", "/app1/ifd/exif/{ushort=37386}", "/app1/ifd/{ushort=37386}", "/ifd/exif/{ushort=37386}");
        if (focal is > 0)
            exif.FocalLength = ExifInfo.FormatFocalValue(focal.Value);

        var focal35 = QueryDouble(meta, "System.Photo.FocalLengthInFilm", "/app1/ifd/exif/{ushort=41989}", "/app1/ifd/{ushort=41989}", "/ifd/exif/{ushort=41989}");
        if (focal35 is > 0)
            exif.FocalLength35mm = ExifInfo.FormatFocalValue(focal35.Value);

        // 4. Aperture (FNumber)
        var fNumber = QueryDouble(meta, "System.Photo.FNumber", "/app1/ifd/exif/{ushort=33437}", "/app1/ifd/{ushort=33437}", "/ifd/exif/{ushort=33437}");
        if (fNumber is > 0)
            exif.Aperture = ExifInfo.FormatApertureValue(fNumber.Value);

        // 5. Shutter Speed (ExposureTime)
        var exposure = QueryDouble(meta, "System.Photo.ExposureTime", "/app1/ifd/exif/{ushort=33434}", "/app1/ifd/{ushort=33434}", "/ifd/exif/{ushort=33434}");
        if (exposure is > 0)
            exif.ShutterSpeed = ExifInfo.FormatShutterValue(exposure.Value);

        // 6. ISO
        var iso = QueryDouble(meta, "System.Photo.ISOSpeed", "/app1/ifd/exif/{ushort=34855}", "/app1/ifd/{ushort=34855}", "/ifd/exif/{ushort=34855}");
        if (iso is > 0)
            exif.Iso = ((int)Math.Round(iso.Value)).ToString(CultureInfo.InvariantCulture);

        // 7. Date Taken
        exif.DateTaken = QueryDateTaken(meta);

        // 8. Orientation
        exif.Orientation = ReadOrientation(meta);

        exif.HasExif = !string.IsNullOrEmpty(exif.Make) ||
                       !string.IsNullOrEmpty(exif.Model) ||
                       !string.IsNullOrEmpty(exif.ShutterSpeed) ||
                       !string.IsNullOrEmpty(exif.Aperture) ||
                       !string.IsNullOrEmpty(exif.Iso) ||
                       !string.IsNullOrEmpty(exif.FocalLength);

        return exif;
    }

    private static int ReadOrientation(BitmapMetadata meta)
    {
        var val = QueryDouble(meta, "System.Photo.Orientation", "/app1/ifd/{ushort=274}", "/ifd/{ushort=274}");
        if (val is >= 1 and <= 8) return (int)val.Value;
        return 1;
    }

    private static string QueryDateTaken(BitmapMetadata meta)
    {
        var raw = QueryObject(meta, "System.Photo.DateTaken", "/app1/ifd/exif/{ushort=36867}", "/ifd/exif/{ushort=36867}", "/app1/ifd/{ushort=306}");
        if (raw is DateTime dt)
            return dt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        if (raw is string s && !string.IsNullOrWhiteSpace(s))
        {
            s = s.Trim();
            if (DateTime.TryParseExact(s, "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                return parsed.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed2))
                return parsed2.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            return s;
        }

        if (!string.IsNullOrWhiteSpace(meta.DateTaken))
        {
            if (DateTime.TryParse(meta.DateTaken, out var mdt))
                return mdt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            return meta.DateTaken;
        }

        return string.Empty;
    }

    private static object? QueryObject(BitmapMetadata meta, params string[] queries)
    {
        foreach (var q in queries)
        {
            try
            {
                if (meta.ContainsQuery(q))
                {
                    var val = meta.GetQuery(q);
                    if (val != null) return val;
                }
            }
            catch
            {
                // Ignore unsupported query paths on certain formats (e.g. PNG/WebP)
            }
        }
        return null;
    }

    private static string? QueryString(BitmapMetadata meta, params string[] queries)
    {
        var obj = QueryObject(meta, queries);
        return obj switch
        {
            string s => s,
            string[] arr when arr.Length > 0 => arr[0],
            _ => null
        };
    }

    private static double? QueryDouble(BitmapMetadata meta, params string[] queries)
    {
        var obj = QueryObject(meta, queries);
        if (obj == null) return null;

        switch (obj)
        {
            case double d: return d;
            case float f: return f;
            case ushort us: return us;
            case short sh: return sh;
            case uint ui: return ui;
            case int i: return i;
            case ulong ul:
                {
                    // WIC encodes EXIF URational as (denom << 32) | numer
                    uint numer = (uint)(ul & 0xFFFFFFFF);
                    uint denom = (uint)(ul >> 32);
                    if (denom == 0) return numer;
                    return (double)numer / denom;
                }
            case long l:
                {
                    int numer = (int)(l & 0xFFFFFFFF);
                    int denom = (int)(l >> 32);
                    if (denom == 0) return numer;
                    return (double)numer / denom;
                }
            case ushort[] usArr when usArr.Length > 0:
                return usArr[0];
            case uint[] uiArr when uiArr.Length > 0:
                return uiArr[0];
            case string s when double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed):
                return parsed;
            default:
                return null;
        }
    }

    private static string CleanString(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        return input.Trim('\0', ' ', '\t', '\r', '\n');
    }

    private static BitmapSource ApplyOrientation(BitmapSource source, int orientation)
    {
        Transform? transform = orientation switch
        {
            2 => new ScaleTransform(-1, 1),
            3 => new RotateTransform(180),
            4 => new ScaleTransform(1, -1),
            5 => new TransformGroup { Children = { new RotateTransform(90), new ScaleTransform(-1, 1) } },
            6 => new RotateTransform(90),
            7 => new TransformGroup { Children = { new RotateTransform(270), new ScaleTransform(-1, 1) } },
            8 => new RotateTransform(270),
            _ => null
        };

        if (transform == null) return source;

        var tb = new TransformedBitmap();
        tb.BeginInit();
        tb.Source = source;
        tb.Transform = transform;
        tb.EndInit();
        return tb;
    }
}
