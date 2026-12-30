using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using WaterMask.Models;

namespace WaterMask.Services;

public static class PresetService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private static string PresetsFilePath
    {
        get
        {
            var baseDir = AppContext.BaseDirectory;
            return Path.Combine(baseDir, "presets.json");
        }
    }

    public static List<WatermarkPreset> LoadPresets()
    {
        try
        {
            if (File.Exists(PresetsFilePath))
            {
                var json = File.ReadAllText(PresetsFilePath);
                var list = JsonSerializer.Deserialize<List<WatermarkPreset>>(json, JsonOptions);
                if (list is { Count: > 0 }) return list;
            }
        }
        catch
        {
            // Fallback to built-in defaults if file is corrupted
        }

        return GetDefaultPresets();
    }

    public static void SavePresets(IEnumerable<WatermarkPreset> presets)
    {
        try
        {
            var json = JsonSerializer.Serialize(presets, JsonOptions);
            File.WriteAllText(PresetsFilePath, json);
        }
        catch
        {
            // Ignore read-only folder errors silently
        }
    }

    public static List<WatermarkPreset> GetDefaultPresets()
    {
        var classic = new WatermarkConfig();
        classic.ApplyTemplateDefaults(TemplateStyle.ClassicBottomBar);

        var blur = new WatermarkConfig();
        blur.ApplyTemplateDefaults(TemplateStyle.BlurCard);

        var polaroid = new WatermarkConfig();
        polaroid.ApplyTemplateDefaults(TemplateStyle.PolaroidVintage);

        var cinema = new WatermarkConfig();
        cinema.ApplyTemplateDefaults(TemplateStyle.DarkCinema);

        var inner = new WatermarkConfig();
        inner.ApplyTemplateDefaults(TemplateStyle.InnerOverlay);

        var retro = new WatermarkConfig();
        retro.ApplyTemplateDefaults(TemplateStyle.RetroStamp);

        return
        [
            new WatermarkPreset { Name = "经典白框 · 相机铭牌", Config = classic },
            new WatermarkPreset { Name = "毛玻璃 · 悬浮画框", Config = blur },
            new WatermarkPreset { Name = "拍立得 · 复古白边", Config = polaroid },
            new WatermarkPreset { Name = "暗黑胶片 · 影院框", Config = cinema },
            new WatermarkPreset { Name = "无边框 · 底部内嵌角标", Config = inner },
            new WatermarkPreset { Name = "复古石英 · 胶片时间戳", Config = retro }
        ];
    }
}
