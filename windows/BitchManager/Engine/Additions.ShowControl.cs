using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BitchManager.Models;
using BitchManager.Platform;

namespace BitchManager.Engine;

/// <summary>
/// MIDI Router "MIDI Studio Icon" menu (Swift applyBitchBoyMIDIStudioIcon / chooseCustomMIDIStudioIconFromDisk).
/// Windows has no Audio MIDI Setup device images (CoreMIDI kMIDIPropertyImage), so the 128×128 PNG is rendered the same
/// way and saved to %APPDATA%\BitchManager\BitchBoy_MIDIStudio_Icon.png.
/// </summary>
public sealed partial class BitchBoyEngine
{
    public static string MIDIStudioIconPath => Path.Combine(Prefs.AppDir, "BitchBoy_MIDIStudio_Icon.png");

    public void ApplyBitchBoyMIDIStudioIcon(string style = "MASCOT", string? customFilePath = null, bool silent = false)
    {
        BitmapSource? source = null;
        if (customFilePath != null) source = LoadIconSource(new Uri(customFilePath, UriKind.Absolute));
        if (source == null)
        {
            source = style switch
            {
                "BADGE" => LoadIconSource(new Uri("pack://application:,,,/Assets/appicon.png")),
                "LOGO" => LoadIconSource(new Uri("pack://application:,,,/Assets/appicon.png")),
                _ => LoadIconSource(new Uri("pack://application:,,,/Assets/squirrel.png"))
                     ?? LoadIconSource(new Uri("pack://application:,,,/Assets/appicon.png")),
            };
        }
        if (source == null)
        {
            if (!silent) Log("Could not load BitchBoy icon image for MIDI Studio.");
            return;
        }

        // Render a crisp 128x128 PNG, the image fitted into 120x120 and centred (same as the Mac build).
        var w = Math.Max(1.0, source.PixelWidth);
        var h = Math.Max(1.0, source.PixelHeight);
        var scale = Math.Min(120.0 / w, 120.0 / h);
        var dw = w * scale;
        var dh = h * scale;
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var dc = visual.RenderOpen())
            dc.DrawImage(source, new Rect((128 - dw) / 2, (128 - dh) / 2, dw, dh));
        var rtb = new RenderTargetBitmap(128, 128, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));

        string? saved = null;
        try
        {
            Directory.CreateDirectory(Prefs.AppDir);
            using var fs = File.Create(MIDIStudioIconPath);
            encoder.Save(fs);
            saved = MIDIStudioIconPath;
        }
        catch { }
        if (saved == null) return;

        if (!silent)
        {
            Play(SoundEffect.PresetSwitch);
            Log($"Saved BitchBoy icon to {saved}");
        }
    }

    public void ChooseCustomMIDIStudioIconFromDisk()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Choose Custom Image for BitchBoy MIDI Icon",
            Filter = "Images (*.png;*.jpg;*.jpeg;*.tif;*.tiff;*.bmp;*.ico)|*.png;*.jpg;*.jpeg;*.tif;*.tiff;*.bmp;*.ico",
            Multiselect = false,
        };
        if (dlg.ShowDialog() == true)
            ApplyBitchBoyMIDIStudioIcon("CUSTOM", dlg.FileName, false);
    }

    private static BitmapSource? LoadIconSource(Uri uri)
    {
        try
        {
            var img = new BitmapImage();
            img.BeginInit();
            img.UriSource = uri;
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch
        {
            return null;
        }
    }
}
