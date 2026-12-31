using System;
using System.IO;
using System.Text.Json;

namespace Freefify
{
    // The order matters: it matches the list in SettingsWindow
    public enum OverlayPosition
    {
        TopLeft, TopCenter, TopRight,
        MiddleLeft, MiddleCenter, MiddleRight,
        BottomLeft, BottomCenter, BottomRight,
        Custom
    }

    public class OverlaySettings
    {
        public OverlayPosition Position { get; set; } = OverlayPosition.MiddleCenter;
        public double FontSize { get; set; } = 36;
        public double DimOpacity { get; set; } = 0.3;
        public double CustomLeft { get; set; }
        public double CustomTop { get; set; }
        public double CustomWidth { get; set; }
        public double CustomHeight { get; set; }

        private static readonly string FilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Freefify", "overlay.json");

        public static OverlaySettings Current { get; } = Load();

        private static OverlaySettings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonSerializer.Deserialize<OverlaySettings>(File.ReadAllText(FilePath)) ?? new();
            }
            catch { /* broken file: use defaults */ }
            return new();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Save failed: {ex.Message}");
            }
        }
    }
}