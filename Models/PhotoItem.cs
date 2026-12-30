using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;

namespace WaterMask.Models;

public sealed class PhotoItem : INotifyPropertyChanged
{
    public string FilePath { get; init; } = string.Empty;
    public string FileName => Path.GetFileName(FilePath);

    private BitmapSource? _thumbnail;
    public BitmapSource? Thumbnail
    {
        get => _thumbnail;
        set { _thumbnail = value; OnPropertyChanged(); }
    }

    private ExifInfo _exif = new();
    public ExifInfo Exif
    {
        get => _exif;
        set { _exif = value; OnPropertyChanged(); OnPropertyChanged(nameof(SummaryText)); }
    }

    private WatermarkConfig _config = new();
    public WatermarkConfig Config
    {
        get => _config;
        set { _config = value; OnPropertyChanged(); }
    }

    public string SummaryText
    {
        get
        {
            var cam = string.IsNullOrWhiteSpace(Exif.DisplayCamera) ? "无相机信息" : Exif.DisplayCamera;
            var p = Exif.SummaryLine;
            return string.IsNullOrWhiteSpace(p) ? cam : $"{cam}\n{p}";
        }
    }

    public void NotifyExifChanged()
    {
        OnPropertyChanged(nameof(Exif));
        OnPropertyChanged(nameof(SummaryText));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
