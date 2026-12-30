using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace WaterMask.Views;

public sealed class ColorPickerWindow : Window
{
    private readonly Slider _sldR;
    private readonly Slider _sldG;
    private readonly Slider _sldB;
    private readonly Border _previewBox;
    private readonly TextBox _txtHex;
    private bool _updating;

    public string SelectedHex { get; private set; }

    public ColorPickerWindow(Color initialColor)
    {
        Title = "选择颜色";
        Width = 310;
        Height = 290;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;
        Background = new SolidColorBrush(Color.FromRgb(22, 25, 34));

        SelectedHex = $"#{initialColor.R:X2}{initialColor.G:X2}{initialColor.B:X2}";

        var root = new StackPanel { Margin = new Thickness(16) };

        // Preview + Hex row
        var topRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        _previewBox = new Border
        {
            Height = 32,
            CornerRadius = new CornerRadius(6),
            BorderBrush = new SolidColorBrush(Color.FromRgb(71, 85, 105)),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(initialColor)
        };
        Grid.SetColumn(_previewBox, 0);

        _txtHex = new TextBox
        {
            Text = SelectedHex,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _txtHex.TextChanged += TxtHex_TextChanged;
        Grid.SetColumn(_txtHex, 2);

        topRow.Children.Add(_previewBox);
        topRow.Children.Add(_txtHex);
        root.Children.Add(topRow);

        // Quick swatches
        var swatches = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
        string[] palette =
        [
            "#FFFFFF", "#F9F7F2", "#E2E8F0", "#94A3B8", "#475569", "#14171F", "#000000",
            "#EF4444", "#F59E0B", "#10B981", "#38BDF8", "#6366F1", "#EC4899", "#D97706"
        ];
        foreach (var hex in palette)
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            var b = new Button
            {
                Width = 22,
                Height = 22,
                Margin = new Thickness(0, 0, 5, 5),
                Background = new SolidColorBrush(c),
                Style = (Style)Application.Current.FindResource("SwatchButton")
            };
            b.Click += (_, _) => SetColor(c);
            swatches.Children.Add(b);
        }
        root.Children.Add(swatches);

        // RGB Sliders
        _sldR = CreateChannelRow(root, "R", initialColor.R, Color.FromRgb(239, 68, 68));
        _sldG = CreateChannelRow(root, "G", initialColor.G, Color.FromRgb(34, 197, 94));
        _sldB = CreateChannelRow(root, "B", initialColor.B, Color.FromRgb(56, 189, 248));

        // Buttons
        var btnRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 10, 0, 0)
        };
        var cancelBtn = new Button
        {
            Content = "取消",
            Style = (Style)Application.Current.FindResource("StudioButton"),
            Margin = new Thickness(0, 0, 8, 0),
            IsCancel = true
        };
        var okBtn = new Button
        {
            Content = "确定",
            Style = (Style)Application.Current.FindResource("PrimaryButton"),
            IsDefault = true
        };
        okBtn.Click += (_, _) => { DialogResult = true; Close(); };
        btnRow.Children.Add(cancelBtn);
        btnRow.Children.Add(okBtn);
        root.Children.Add(btnRow);

        Content = root;
    }

    private Slider CreateChannelRow(StackPanel parent, string label, byte value, Color accent)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var lbl = new TextBlock
        {
            Text = label,
            Foreground = new SolidColorBrush(accent),
            FontWeight = FontWeights.Bold,
            VerticalAlignment = VerticalAlignment.Center
        };
        var sld = new Slider
        {
            Minimum = 0,
            Maximum = 255,
            Value = value,
            IsSnapToTickEnabled = true,
            TickFrequency = 1
        };
        sld.ValueChanged += (_, _) => OnSliderChanged();
        Grid.SetColumn(lbl, 0);
        Grid.SetColumn(sld, 1);
        row.Children.Add(lbl);
        row.Children.Add(sld);
        parent.Children.Add(row);
        return sld;
    }

    private void OnSliderChanged()
    {
        if (_updating) return;
        var c = Color.FromRgb((byte)_sldR.Value, (byte)_sldG.Value, (byte)_sldB.Value);
        SetColor(c);
    }

    private void TxtHex_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updating) return;
        try
        {
            if (ColorConverter.ConvertFromString(_txtHex.Text.Trim()) is Color c)
                SetColor(c, skipTextBox: true);
        }
        catch
        {
            // Ignore partial hex while typing
        }
    }

    private void SetColor(Color c, bool skipTextBox = false)
    {
        _updating = true;
        _sldR.Value = c.R;
        _sldG.Value = c.G;
        _sldB.Value = c.B;
        _previewBox.Background = new SolidColorBrush(c);
        SelectedHex = $"#{c.R:X2}{c.G:X2}{c.B:X2}";
        if (!skipTextBox) _txtHex.Text = SelectedHex;
        _updating = false;
    }
}
