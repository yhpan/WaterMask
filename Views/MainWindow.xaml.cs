using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WaterMask.Models;
using WaterMask.Services;

namespace WaterMask.Views;

public partial class MainWindow : Window
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".tif", ".tiff", ".webp"
    };

    private readonly ObservableCollection<PhotoItem> _photos = [];
    private List<WatermarkPreset> _presets = [];
    private WatermarkConfig _activeConfig = new();
    private BitmapSource? _currentPreviewSource;
    private bool _isSyncingUi = true;

    // Drag-to-position state on preview canvas
    private bool _isDraggingWatermark;
    private Point _dragStartPoint;
    private double _dragStartOffsetX;
    private double _dragStartOffsetY;

    public MainWindow()
    {
        InitializeComponent();
        PhotoListBox.ItemsSource = _photos;
        InitializeStaticDropdowns();
        LoadPresetsAndDefaults();
        RefreshTemplateThumbnails(null, null);
    }

    private void InitializeStaticDropdowns()
    {
        _isSyncingUi = true;

        var preferredFonts = new[]
        {
            "Segoe UI", "Microsoft YaHei UI", "Bahnschrift", "Georgia",
            "Consolas", "Arial", "Times New Roman", "Calibri", "Cambria"
        };

        var systemFonts = Fonts.SystemFontFamilies
            .Select(f => f.Source)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var orderedFonts = preferredFonts
            .Where(f => systemFonts.Contains(f, StringComparer.OrdinalIgnoreCase))
            .Concat(systemFonts.Except(preferredFonts, StringComparer.OrdinalIgnoreCase))
            .ToList();

        CmbFontFamily.ItemsSource = orderedFonts;
        CmbFontFamily.SelectedItem = orderedFonts.FirstOrDefault(f => f.Equals("Segoe UI", StringComparison.OrdinalIgnoreCase))
                                     ?? orderedFonts.FirstOrDefault();

        CmbBrandLogo.ItemsSource = BrandLogoProvider.SupportedBrands;
        CmbBrandLogo.SelectedItem = "Auto";

        _isSyncingUi = false;
    }

    private void LoadPresetsAndDefaults()
    {
        _presets = PresetService.LoadPresets();
        _isSyncingUi = true;
        CmbPresets.ItemsSource = null;
        CmbPresets.ItemsSource = _presets;
        if (_presets.Count > 0)
        {
            CmbPresets.SelectedIndex = 0;
            _activeConfig = _presets[0].Config.Clone();
        }
        else
        {
            _activeConfig.ApplyTemplateDefaults(TemplateStyle.ClassicBottomBar);
        }
        _isSyncingUi = false;
        SyncUiFromConfig(_activeConfig);
    }

    // ----------------- Photo Importing & Drag-Drop -----------------

    private void BtnAddPhotos_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "选择照片 (支持多选)",
            Multiselect = true,
            Filter = "图片文件|*.jpg;*.jpeg;*.png;*.tif;*.tiff;*.bmp;*.webp|所有文件|*.*"
        };
        if (dlg.ShowDialog() == true)
            _ = AddPhotoFilesAsync(dlg.FileNames);
    }

    private void BtnAddFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "选择包含照片的文件夹"
        };
        if (dlg.ShowDialog() == true && Directory.Exists(dlg.FolderName))
        {
            var files = Directory.EnumerateFiles(dlg.FolderName, "*.*", SearchOption.TopDirectoryOnly)
                .Where(f => SupportedExtensions.Contains(Path.GetExtension(f)))
                .ToArray();
            _ = AddPhotoFilesAsync(files);
        }
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] dropped) return;

        var files = new List<string>();
        foreach (var path in dropped)
        {
            if (File.Exists(path) && SupportedExtensions.Contains(Path.GetExtension(path)))
                files.Add(path);
            else if (Directory.Exists(path))
                files.AddRange(Directory.EnumerateFiles(path, "*.*", SearchOption.TopDirectoryOnly)
                    .Where(f => SupportedExtensions.Contains(Path.GetExtension(f))));
        }

        if (files.Count > 0)
            _ = AddPhotoFilesAsync(files);
    }

    private async Task AddPhotoFilesAsync(IEnumerable<string> paths)
    {
        var existing = new HashSet<string>(_photos.Select(p => p.FilePath), StringComparer.OrdinalIgnoreCase);
        var toAdd = paths.Where(p => File.Exists(p) && SupportedExtensions.Contains(Path.GetExtension(p)) && !existing.Contains(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (toAdd.Count == 0) return;

        TxtStatusBar.Text = $"正在读取 {toAdd.Count} 张照片的 EXIF 信息...";
        var loadedItems = await Task.Run(() =>
        {
            var list = new List<PhotoItem>(toAdd.Count);
            foreach (var file in toAdd)
            {
                try
                {
                    var exif = ExifReader.ReadExifOnly(file);
                    var thumb = ExifReader.LoadThumbnail(file, 160);
                    list.Add(new PhotoItem
                    {
                        FilePath = file,
                        Exif = exif,
                        Thumbnail = thumb,
                        Config = _activeConfig.Clone()
                    });
                }
                catch
                {
                    // Skip unreadable image files
                }
            }
            return list;
        });

        foreach (var item in loadedItems)
            _photos.Add(item);

        UpdateQueueState();
        if (PhotoListBox.SelectedItem == null && _photos.Count > 0)
            PhotoListBox.SelectedIndex = 0;

        TxtStatusBar.Text = $"已导入 {loadedItems.Count} 张照片 (共 {_photos.Count} 张)";
    }

    private void BtnRemovePhoto_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: PhotoItem item })
        {
            int idx = _photos.IndexOf(item);
            _photos.Remove(item);
            UpdateQueueState();
            if (_photos.Count > 0)
                PhotoListBox.SelectedIndex = Math.Clamp(idx, 0, _photos.Count - 1);
            else
            {
                _currentPreviewSource = null;
                PreviewImage.Source = null;
                TxtOutputDims.Text = string.Empty;
                TxtPreviewMeta.Text = "拖入照片开始创作 · 支持直接在预览图上拖拽微调水印位置";
                RefreshTemplateThumbnails(null, null);
            }
        }
    }

    private void BtnClearAll_Click(object sender, RoutedEventArgs e)
    {
        _photos.Clear();
        _currentPreviewSource = null;
        PreviewImage.Source = null;
        TxtOutputDims.Text = string.Empty;
        TxtPreviewMeta.Text = "拖入照片开始创作 · 支持直接在预览图上拖拽微调水印位置";
        RefreshTemplateThumbnails(null, null);
        UpdateQueueState();
    }

    private void UpdateQueueState()
    {
        bool hasPhotos = _photos.Count > 0;
        TxtQueueHeader.Text = $"照片队列 ({_photos.Count})";
        EmptyDropZone.Visibility = hasPhotos ? Visibility.Collapsed : Visibility.Visible;
        BtnExportCurrent.IsEnabled = hasPhotos;
        BtnExportAll.IsEnabled = hasPhotos;
        BtnApplyAll.IsEnabled = hasPhotos;
        BtnClearAll.IsEnabled = hasPhotos;
    }

    private void PhotoListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PhotoListBox.SelectedItem is not PhotoItem item) return;

        _activeConfig = item.Config.Clone();
        SyncUiFromConfig(_activeConfig);
        SyncUiFromExif(item.Exif);

        try
        {
            // Cache a 1400px working bitmap for ultra-fast interactive preview rendering
            var (fullImg, exif) = ExifReader.LoadImageAndExif(item.FilePath);
            if (!item.Exif.HasExif && exif.HasExif)
            {
                item.Exif = exif;
                SyncUiFromExif(exif);
            }
            item.Exif.PixelWidth = fullImg.PixelWidth;
            item.Exif.PixelHeight = fullImg.PixelHeight;

            if (Math.Max(fullImg.PixelWidth, fullImg.PixelHeight) > 1400)
            {
                double scale = 1400.0 / Math.Max(fullImg.PixelWidth, fullImg.PixelHeight);
                var scaled = new TransformedBitmap(fullImg, new ScaleTransform(scale, scale));
                if (scaled.CanFreeze) scaled.Freeze();
                _currentPreviewSource = scaled;
            }
            else
            {
                _currentPreviewSource = fullImg;
            }

            RenderCurrentPreview();
            RefreshTemplateThumbnails(_currentPreviewSource, item.Exif);
        }
        catch (Exception ex)
        {
            TxtStatusBar.Text = $"加载图片失败: {ex.Message}";
        }
    }

    private void RefreshTemplateThumbnails(BitmapSource? photoSource, ExifInfo? photoExif)
    {
        var thumbSrc = photoSource ?? CreateSamplePreviewPhoto();
        var thumbExif = photoExif ?? new ExifInfo
        {
            Make = "SONY",
            Model = "ILCE-7M4",
            LensModel = "FE 35mm F1.4 GM",
            FocalLength = "35mm",
            Aperture = "f/1.8",
            ShutterSpeed = "1/1000s",
            Iso = "100",
            DateTaken = "2026-12-18",
            HasExif = true
        };

        (TemplateStyle Style, Image Target)[] slots =
        [
            (TemplateStyle.ClassicBottomBar, ImgTplClassic),
            (TemplateStyle.BlurCard, ImgTplBlur),
            (TemplateStyle.PolaroidVintage, ImgTplPolaroid),
            (TemplateStyle.DarkCinema, ImgTplCinema),
            (TemplateStyle.InnerOverlay, ImgTplInner),
            (TemplateStyle.RetroStamp, ImgTplRetro)
        ];

        foreach (var (style, target) in slots)
        {
            var cfg = new WatermarkConfig();
            cfg.ApplyTemplateDefaults(style);
            target.Source = PhotoRenderer.Render(thumbSrc, thumbExif, cfg, maxTargetEdge: 360);
        }
    }

    private static BitmapSource CreateSamplePreviewPhoto()
    {
        const int w = 480;
        const int h = 320;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            var sky = new LinearGradientBrush(
                Color.FromRgb(18, 28, 52),
                Color.FromRgb(217, 119, 6),
                new Point(0, 0),
                new Point(0, 1));
            dc.DrawRectangle(sky, null, new Rect(0, 0, w, h));

            var sun = new SolidColorBrush(Color.FromArgb(235, 253, 224, 71));
            dc.DrawEllipse(sun, null, new Point(w * 0.68, h * 0.34), 34, 34);

            var mtnGeom = new StreamGeometry();
            using (var gc = mtnGeom.Open())
            {
                gc.BeginFigure(new Point(0, h), true, true);
                gc.LineTo(new Point(0, h * 0.72), true, false);
                gc.LineTo(new Point(w * 0.28, h * 0.46), true, false);
                gc.LineTo(new Point(w * 0.56, h * 0.68), true, false);
                gc.LineTo(new Point(w * 0.80, h * 0.44), true, false);
                gc.LineTo(new Point(w, h * 0.64), true, false);
                gc.LineTo(new Point(w, h), true, false);
            }
            mtnGeom.Freeze();
            dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(20, 26, 40)), null, mtnGeom);
        }

        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        if (rtb.CanFreeze) rtb.Freeze();
        return rtb;
    }

    // ----------------- Live Preview Rendering -----------------

    private void RenderCurrentPreview()
    {
        if (_currentPreviewSource == null || PhotoListBox.SelectedItem is not PhotoItem item) return;

        var rendered = PhotoRenderer.Render(_currentPreviewSource, item.Exif, _activeConfig, maxTargetEdge: 1400);
        PreviewImage.Source = rendered;

        // Calculate exact full-res output estimate
        double scaleBack = Math.Max(item.Exif.PixelWidth, item.Exif.PixelHeight) /
                           (double)Math.Max(_currentPreviewSource.PixelWidth, _currentPreviewSource.PixelHeight);
        int estW = (int)Math.Round(rendered.PixelWidth * scaleBack);
        int estH = (int)Math.Round(rendered.PixelHeight * scaleBack);
        if (_activeConfig.MaxOutputEdge > 0 && Math.Max(estW, estH) > _activeConfig.MaxOutputEdge)
        {
            double capScale = (double)_activeConfig.MaxOutputEdge / Math.Max(estW, estH);
            estW = (int)Math.Round(estW * capScale);
            estH = (int)Math.Round(estH * capScale);
        }

        TxtPreviewMeta.Text = $"{item.FileName}  ·  原图 {item.Exif.PixelWidth}×{item.Exif.PixelHeight}";
        TxtOutputDims.Text = $"预计输出 {estW}×{estH}";
    }

    // ----------------- Config & UI Synchronization -----------------

    private void SyncUiFromConfig(WatermarkConfig cfg)
    {
        _isSyncingUi = true;

        TplClassic.IsChecked = cfg.Template == TemplateStyle.ClassicBottomBar;
        TplBlur.IsChecked = cfg.Template == TemplateStyle.BlurCard;
        TplPolaroid.IsChecked = cfg.Template == TemplateStyle.PolaroidVintage;
        TplCinema.IsChecked = cfg.Template == TemplateStyle.DarkCinema;
        TplInner.IsChecked = cfg.Template == TemplateStyle.InnerOverlay;
        TplRetro.IsChecked = cfg.Template == TemplateStyle.RetroStamp;

        SelectComboByTag(CmbAspectRatio, cfg.AspectRatio.ToString());
        SelectComboByTag(CmbBarPos, cfg.BarPosition.ToString());

        SldPadding.Value = cfg.BorderPaddingPercent;
        SldBarHeight.Value = cfg.BottomBarHeightPercent;
        SldCorner.Value = cfg.CornerRadius;
        SldShadow.Value = cfg.ShadowIntensity;
        SldBlur.Value = cfg.BlurRadius;
        SldBlurDim.Value = cfg.BlurDimAmount;

        AncTL.IsChecked = cfg.Anchor == WatermarkAnchor.TopLeft;
        AncTC.IsChecked = cfg.Anchor == WatermarkAnchor.TopCenter;
        AncTR.IsChecked = cfg.Anchor == WatermarkAnchor.TopRight;
        AncML.IsChecked = cfg.Anchor == WatermarkAnchor.MiddleLeft;
        AncC.IsChecked = cfg.Anchor == WatermarkAnchor.Center;
        AncMR.IsChecked = cfg.Anchor == WatermarkAnchor.MiddleRight;
        AncBL.IsChecked = cfg.Anchor == WatermarkAnchor.BottomLeft;
        AncBC.IsChecked = cfg.Anchor == WatermarkAnchor.BottomCenter;
        AncBR.IsChecked = cfg.Anchor == WatermarkAnchor.BottomRight;

        SldOffsetX.Value = cfg.OffsetXPercent;
        SldOffsetY.Value = cfg.OffsetYPercent;

        TxtBgColor.Text = cfg.BackgroundColor;
        TxtPrimaryColor.Text = cfg.PrimaryTextColor;
        TxtSecondaryColor.Text = cfg.SecondaryTextColor;

        if (!string.IsNullOrEmpty(cfg.FontFamily))
            CmbFontFamily.SelectedItem = cfg.FontFamily;

        SldFontScale.Value = cfg.FontScale;
        SldOpacity.Value = cfg.WatermarkOpacity;
        ChkBoldPrimary.IsChecked = cfg.BoldPrimary;
        ChkPillBackdrop.IsChecked = cfg.InnerPillBackdrop;
        ChkTextShadow.IsChecked = cfg.InnerTextShadow;

        ChkShowLogo.IsChecked = cfg.ShowBrandLogo;
        CmbBrandLogo.SelectedItem = BrandLogoProvider.SupportedBrands.Contains(cfg.BrandLogoOverride)
            ? cfg.BrandLogoOverride
            : "Auto";
        SldLogoScale.Value = cfg.LogoScale;

        TxtCustomSig.Text = cfg.CustomSignature;
        ChkShowCamera.IsChecked = cfg.ShowCameraName;
        ChkShowLens.IsChecked = cfg.ShowLensName;
        ChkShowParams.IsChecked = cfg.ShowExposureParams;
        ChkShowDate.IsChecked = cfg.ShowDateTaken;
        ChkShowDivider.IsChecked = cfg.ShowDivider;
        TxtParamsFormat.Text = cfg.ParamsFormat;

        SelectComboByTag(CmbExportFormat, cfg.ExportAsPng ? "PNG" : "JPG");
        SelectComboByTag(CmbMaxEdge, cfg.MaxOutputEdge.ToString());
        SldJpegQuality.Value = cfg.JpegQuality;
        TxtSuffix.Text = cfg.FileSuffix;

        UpdateSliderReadouts(cfg);
        _isSyncingUi = false;
    }

    private void SyncUiFromExif(ExifInfo exif)
    {
        _isSyncingUi = true;
        TxtExifMake.Text = exif.Make;
        TxtExifModel.Text = exif.Model;
        TxtExifLens.Text = exif.LensModel;
        TxtExifFocal.Text = exif.FocalLength;
        TxtExifAperture.Text = exif.Aperture;
        TxtExifShutter.Text = exif.ShutterSpeed;
        TxtExifIso.Text = exif.Iso;
        TxtExifDate.Text = exif.DateTaken;
        _isSyncingUi = false;
    }

    private void UpdateSliderReadouts(WatermarkConfig cfg)
    {
        ValPadding.Text = $"{cfg.BorderPaddingPercent:0.0}%";
        ValBarHeight.Text = $"{cfg.BottomBarHeightPercent:0.0}%";
        ValCorner.Text = $"{cfg.CornerRadius:0}";
        ValShadow.Text = $"{cfg.ShadowIntensity:0.00}";
        ValBlur.Text = $"{cfg.BlurRadius:0}";
        ValBlurDim.Text = $"{cfg.BlurDimAmount:0.00}";
        ValOffsetX.Text = $"{cfg.OffsetXPercent:+0;-0;0}%";
        ValOffsetY.Text = $"{cfg.OffsetYPercent:+0;-0;0}%";
        ValFontScale.Text = $"{cfg.FontScale:0.00}x";
        ValOpacity.Text = $"{cfg.WatermarkOpacity * 100:0}%";
        ValLogoScale.Text = $"{cfg.LogoScale:0.00}x";
        ValJpegQuality.Text = $"{cfg.JpegQuality}";
    }

    private void CommitConfigFromUi()
    {
        if (_isSyncingUi || !IsLoaded) return;

        if (CmbAspectRatio.SelectedItem is ComboBoxItem { Tag: string aspectTag } &&
            Enum.TryParse<CanvasAspectRatio>(aspectTag, out var aspect))
            _activeConfig.AspectRatio = aspect;

        if (CmbBarPos.SelectedItem is ComboBoxItem { Tag: string barTag } &&
            Enum.TryParse<BorderBarPosition>(barTag, out var barPos))
            _activeConfig.BarPosition = barPos;

        _activeConfig.BorderPaddingPercent = Math.Round(SldPadding.Value, 1);
        _activeConfig.BottomBarHeightPercent = Math.Round(SldBarHeight.Value, 1);
        _activeConfig.CornerRadius = Math.Round(SldCorner.Value, 0);
        _activeConfig.ShadowIntensity = Math.Round(SldShadow.Value, 2);
        _activeConfig.BlurRadius = Math.Round(SldBlur.Value, 0);
        _activeConfig.BlurDimAmount = Math.Round(SldBlurDim.Value, 2);

        _activeConfig.OffsetXPercent = Math.Round(SldOffsetX.Value, 1);
        _activeConfig.OffsetYPercent = Math.Round(SldOffsetY.Value, 1);

        _activeConfig.BackgroundColor = TxtBgColor.Text.Trim();
        _activeConfig.PrimaryTextColor = TxtPrimaryColor.Text.Trim();
        _activeConfig.SecondaryTextColor = TxtSecondaryColor.Text.Trim();

        if (CmbFontFamily.SelectedItem is string font)
            _activeConfig.FontFamily = font;

        _activeConfig.FontScale = Math.Round(SldFontScale.Value, 2);
        _activeConfig.WatermarkOpacity = Math.Round(SldOpacity.Value, 2);
        _activeConfig.BoldPrimary = ChkBoldPrimary.IsChecked == true;
        _activeConfig.InnerPillBackdrop = ChkPillBackdrop.IsChecked == true;
        _activeConfig.InnerTextShadow = ChkTextShadow.IsChecked == true;

        _activeConfig.ShowBrandLogo = ChkShowLogo.IsChecked == true;
        if (CmbBrandLogo.SelectedItem is string brand)
            _activeConfig.BrandLogoOverride = brand;
        _activeConfig.LogoScale = Math.Round(SldLogoScale.Value, 2);

        _activeConfig.CustomSignature = TxtCustomSig.Text;
        _activeConfig.ShowCameraName = ChkShowCamera.IsChecked == true;
        _activeConfig.ShowLensName = ChkShowLens.IsChecked == true;
        _activeConfig.ShowExposureParams = ChkShowParams.IsChecked == true;
        _activeConfig.ShowDateTaken = ChkShowDate.IsChecked == true;
        _activeConfig.ShowDivider = ChkShowDivider.IsChecked == true;
        _activeConfig.ParamsFormat = TxtParamsFormat.Text;

        if (CmbExportFormat.SelectedItem is ComboBoxItem { Tag: string fmtTag })
            _activeConfig.ExportAsPng = fmtTag == "PNG";
        if (CmbMaxEdge.SelectedItem is ComboBoxItem { Tag: string edgeTag } && int.TryParse(edgeTag, out var maxEdge))
            _activeConfig.MaxOutputEdge = maxEdge;
        _activeConfig.JpegQuality = (int)Math.Round(SldJpegQuality.Value);
        _activeConfig.FileSuffix = string.IsNullOrWhiteSpace(TxtSuffix.Text) ? "_wm" : TxtSuffix.Text.Trim();

        UpdateSliderReadouts(_activeConfig);

        if (PhotoListBox.SelectedItem is PhotoItem current)
            current.Config = _activeConfig.Clone();

        RenderCurrentPreview();
    }

    private void ConfigControl_Changed(object sender, RoutedEventArgs e) => CommitConfigFromUi();
    private void ConfigControl_Changed(object sender, SelectionChangedEventArgs e) => CommitConfigFromUi();
    private void ConfigControl_Changed(object sender, RoutedPropertyChangedEventArgs<double> e) => CommitConfigFromUi();
    private void ColorText_Changed(object sender, TextChangedEventArgs e) => CommitConfigFromUi();

    private void ExifText_Changed(object sender, TextChangedEventArgs e)
    {
        if (_isSyncingUi || !IsLoaded || PhotoListBox.SelectedItem is not PhotoItem current) return;

        current.Exif.Make = TxtExifMake.Text;
        current.Exif.Model = TxtExifModel.Text;
        current.Exif.LensModel = TxtExifLens.Text;
        current.Exif.FocalLength = TxtExifFocal.Text;
        current.Exif.Aperture = TxtExifAperture.Text;
        current.Exif.ShutterSpeed = TxtExifShutter.Text;
        current.Exif.Iso = TxtExifIso.Text;
        current.Exif.DateTaken = TxtExifDate.Text;
        current.NotifyExifChanged();

        RenderCurrentPreview();
    }

    private void TemplateCard_Click(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || !IsLoaded) return;
        if (sender is RadioButton { Tag: string tag } && Enum.TryParse<TemplateStyle>(tag, out var style))
        {
            _activeConfig.ApplyTemplateDefaults(style);
            SyncUiFromConfig(_activeConfig);
            if (PhotoListBox.SelectedItem is PhotoItem current)
                current.Config = _activeConfig.Clone();
            RenderCurrentPreview();
        }
    }

    private void AnchorBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi || !IsLoaded) return;
        if (sender is RadioButton { Tag: string tag } && Enum.TryParse<WatermarkAnchor>(tag, out var anchor))
        {
            _activeConfig.Anchor = anchor;
            _activeConfig.OffsetXPercent = 0;
            _activeConfig.OffsetYPercent = 0;
            SyncUiFromConfig(_activeConfig);
            if (PhotoListBox.SelectedItem is PhotoItem current)
                current.Config = _activeConfig.Clone();
            RenderCurrentPreview();
        }
    }

    private void BtnResetOffset_Click(object sender, RoutedEventArgs e)
    {
        _activeConfig.OffsetXPercent = 0;
        _activeConfig.OffsetYPercent = 0;
        SyncUiFromConfig(_activeConfig);
        if (PhotoListBox.SelectedItem is PhotoItem current)
            current.Config = _activeConfig.Clone();
        RenderCurrentPreview();
    }

    // ----------------- Drag-to-Position on Preview -----------------

    private void PreviewImage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (PreviewImage.Source == null) return;
        _isDraggingWatermark = true;
        _dragStartPoint = e.GetPosition(PreviewImage);
        _dragStartOffsetX = _activeConfig.OffsetXPercent;
        _dragStartOffsetY = _activeConfig.OffsetYPercent;
        PreviewImage.CaptureMouse();
    }

    private void PreviewImage_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDraggingWatermark || PreviewImage.ActualWidth <= 0 || PreviewImage.ActualHeight <= 0) return;

        var pos = e.GetPosition(PreviewImage);
        double dxPct = (pos.X - _dragStartPoint.X) / PreviewImage.ActualWidth * 100.0;
        double dyPct = (pos.Y - _dragStartPoint.Y) / PreviewImage.ActualHeight * 100.0;

        _activeConfig.OffsetXPercent = Math.Clamp(Math.Round(_dragStartOffsetX + dxPct, 1), -45, 45);
        _activeConfig.OffsetYPercent = Math.Clamp(Math.Round(_dragStartOffsetY + dyPct, 1), -45, 45);

        _isSyncingUi = true;
        SldOffsetX.Value = _activeConfig.OffsetXPercent;
        SldOffsetY.Value = _activeConfig.OffsetYPercent;
        UpdateSliderReadouts(_activeConfig);
        _isSyncingUi = false;

        if (PhotoListBox.SelectedItem is PhotoItem current)
            current.Config = _activeConfig.Clone();

        RenderCurrentPreview();
    }

    private void PreviewImage_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDraggingWatermark) return;
        _isDraggingWatermark = false;
        PreviewImage.ReleaseMouseCapture();
    }

    // ----------------- Color & Custom Logo Pickers -----------------

    private void Swatch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }) return;
        var parts = tag.Split('|');
        if (parts.Length != 2) return;

        if (parts[0] == "Bg") TxtBgColor.Text = parts[1];
        else if (parts[0] == "Primary") TxtPrimaryColor.Text = parts[1];
        else if (parts[0] == "Secondary") TxtSecondaryColor.Text = parts[1];
    }

    private void BtnPickColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string target }) return;
        var currentHex = target switch
        {
            "Bg" => TxtBgColor.Text,
            "Primary" => TxtPrimaryColor.Text,
            _ => TxtSecondaryColor.Text
        };
        var c = PhotoRenderer.ParseColor(currentHex, Colors.White);

        var dlg = new ColorPickerWindow(c) { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            var hex = dlg.SelectedHex;
            if (target == "Bg") TxtBgColor.Text = hex;
            else if (target == "Primary") TxtPrimaryColor.Text = hex;
            else TxtSecondaryColor.Text = hex;
        }
    }

    private void BtnPickCustomLogo_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "选择自定义 Logo 图片 (推荐透明背景 PNG)",
            Filter = "图片文件|*.png;*.jpg;*.jpeg;*.webp;*.bmp"
        };
        if (dlg.ShowDialog() == true)
        {
            _activeConfig.CustomLogoPath = dlg.FileName;
            _activeConfig.ShowBrandLogo = true;
            SyncUiFromConfig(_activeConfig);
            if (PhotoListBox.SelectedItem is PhotoItem current)
                current.Config = _activeConfig.Clone();
            RenderCurrentPreview();
        }
    }

    private void BtnClearCustomLogo_Click(object sender, RoutedEventArgs e)
    {
        _activeConfig.CustomLogoPath = string.Empty;
        if (PhotoListBox.SelectedItem is PhotoItem current)
            current.Config = _activeConfig.Clone();
        RenderCurrentPreview();
    }

    // ----------------- Presets & Apply All -----------------

    private void CmbPresets_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSyncingUi || CmbPresets.SelectedItem is not WatermarkPreset preset) return;
        _activeConfig = preset.Config.Clone();
        SyncUiFromConfig(_activeConfig);
        if (PhotoListBox.SelectedItem is PhotoItem current)
            current.Config = _activeConfig.Clone();
        RenderCurrentPreview();
    }

    private void BtnSavePreset_Click(object sender, RoutedEventArgs e)
    {
        var name = PromptPresetName($"我的预设 {_presets.Count + 1}");
        if (string.IsNullOrWhiteSpace(name)) return;

        var newPreset = new WatermarkPreset
        {
            Name = name.Trim(),
            Config = _activeConfig.Clone()
        };
        _presets.Add(newPreset);
        PresetService.SavePresets(_presets);

        _isSyncingUi = true;
        CmbPresets.ItemsSource = null;
        CmbPresets.ItemsSource = _presets;
        CmbPresets.SelectedItem = newPreset;
        _isSyncingUi = false;

        TxtStatusBar.Text = $"已保存预设 \"{newPreset.Name}\" 到 presets.json";
    }

    private void BtnDeletePreset_Click(object sender, RoutedEventArgs e)
    {
        if (CmbPresets.SelectedItem is not WatermarkPreset preset || _presets.Count <= 1)
        {
            TxtStatusBar.Text = "至少需要保留一个预设方案";
            return;
        }

        _presets.Remove(preset);
        PresetService.SavePresets(_presets);

        _isSyncingUi = true;
        CmbPresets.ItemsSource = null;
        CmbPresets.ItemsSource = _presets;
        CmbPresets.SelectedIndex = 0;
        _isSyncingUi = false;
    }

    private void BtnApplyToAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in _photos)
            item.Config = _activeConfig.Clone();
        TxtStatusBar.Text = $"已将当前样式与水印设置应用到全部 {_photos.Count} 张照片";
    }

    // ----------------- Export (Single & Batch STA Rendering) -----------------

    private void BtnChooseOutputDir_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "选择水印照片输出目录"
        };
        if (dlg.ShowDialog() == true)
            TxtOutputDir.Text = dlg.FolderName;
    }

    private void BtnExportCurrent_Click(object sender, RoutedEventArgs e)
    {
        if (PhotoListBox.SelectedItem is not PhotoItem current) return;
        _ = ExportBatchAsync([current]);
    }

    private void BtnExportAll_Click(object sender, RoutedEventArgs e)
    {
        if (_photos.Count == 0) return;
        _ = ExportBatchAsync(_photos.ToList());
    }

    private async Task ExportBatchAsync(List<PhotoItem> items)
    {
        string customOutDir = TxtOutputDir.Text.Trim();
        ExportOverlay.Visibility = Visibility.Visible;
        ExportProgressBar.Value = 0;
        ExportProgressBar.Maximum = items.Count;
        TxtExportProgressTitle.Text = items.Count == 1 ? "正在高画质渲染导出..." : $"正在批量导出 {items.Count} 张照片...";

        int succeeded = 0;
        string? lastOutputDir = null;
        string? firstError = null;
        var sw = Stopwatch.StartNew();

        // WPF DrawingVisual & RenderTargetBitmap require an STA thread
        await RunOnStaThreadAsync(() =>
        {
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                var cfg = item.Config;
                var exif = item.Exif;

                Dispatcher.Invoke(() =>
                {
                    TxtExportProgressDetail.Text = $"{i + 1} / {items.Count}  ·  {item.FileName}";
                });

                try
                {
                    var (fullImg, _) = ExifReader.LoadImageAndExif(item.FilePath);
                    var rendered = PhotoRenderer.Render(fullImg, exif, cfg, cfg.MaxOutputEdge);

                    string targetDir = string.IsNullOrEmpty(customOutDir)
                        ? Path.Combine(Path.GetDirectoryName(item.FilePath) ?? AppContext.BaseDirectory, "WaterMask_Output")
                        : customOutDir;

                    string ext = cfg.ExportAsPng ? ".png" : ".jpg";
                    string baseName = Path.GetFileNameWithoutExtension(item.FilePath);
                    string outPath = Path.Combine(targetDir, $"{baseName}{cfg.FileSuffix}{ext}");

                    PhotoRenderer.SaveToFile(rendered, outPath, cfg.ExportAsPng, cfg.JpegQuality);
                    lastOutputDir = targetDir;
                    succeeded++;
                }
                catch (Exception ex)
                {
                    firstError ??= $"{item.FileName}: {ex.Message}";
                }

                int done = i + 1;
                Dispatcher.Invoke(() => ExportProgressBar.Value = done);
            }
        });

        sw.Stop();
        ExportOverlay.Visibility = Visibility.Collapsed;
        TxtStatusBar.Text = firstError == null
            ? $"导出完成: {succeeded}/{items.Count} 张 (耗时 {sw.Elapsed.TotalSeconds:0.1}s) · 目录: {lastOutputDir}"
            : $"导出完成: {succeeded}/{items.Count} 张 (耗时 {sw.Elapsed.TotalSeconds:0.1}s) · 失败示例: {firstError}";

        if (succeeded > 0 && !string.IsNullOrEmpty(lastOutputDir) && Directory.Exists(lastOutputDir))
        {
            var res = MessageBox.Show(
                $"成功导出 {succeeded} 张照片！\n输出目录：{lastOutputDir}\n\n是否立即打开输出文件夹？",
                "WaterMask 导出完成",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);
            if (res == MessageBoxResult.Yes)
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = lastOutputDir,
                    UseShellExecute = true
                });
            }
        }
    }

    private static Task RunOnStaThreadAsync(Action action)
    {
        var tcs = new TaskCompletionSource();
        var thread = new Thread(() =>
        {
            try
            {
                action();
                tcs.SetResult();
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        return tcs.Task;
    }

    private string? PromptPresetName(string defaultName)
    {
        var win = new Window
        {
            Title = "保存预设",
            Width = 340,
            Height = 155,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ResizeMode = ResizeMode.NoResize,
            Background = (Brush)FindResource("BgPanel")
        };

        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = "请输入预设名称:", Margin = new Thickness(0, 0, 0, 8) });
        var tb = new TextBox { Text = defaultName, Margin = new Thickness(0, 0, 0, 12) };
        tb.SelectAll();
        panel.Children.Add(tb);

        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancelBtn = new Button { Content = "取消", Style = (Style)FindResource("StudioButton"), Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
        var okBtn = new Button { Content = "确定", Style = (Style)FindResource("PrimaryButton"), IsDefault = true };
        okBtn.Click += (_, _) => { win.DialogResult = true; win.Close(); };
        btnRow.Children.Add(cancelBtn);
        btnRow.Children.Add(okBtn);
        panel.Children.Add(btnRow);

        win.Content = panel;
        tb.Focus();
        return win.ShowDialog() == true ? tb.Text : null;
    }

    private static void SelectComboByTag(ComboBox combo, string tag)
    {
        foreach (var item in combo.Items)
        {
            if (item is ComboBoxItem cbi && string.Equals(cbi.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedItem = cbi;
                return;
            }
        }
    }
}
