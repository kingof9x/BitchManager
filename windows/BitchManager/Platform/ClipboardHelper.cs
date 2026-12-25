using System.Windows;

namespace BitchManager.Platform;

public static class ClipboardHelper
{
    public static void SetText(string text)
    {
        for (var i = 0; i < 5; i++)
        {
            try
            {
                Clipboard.SetText(text);
                return;
            }
            catch
            {
                Thread.Sleep(20);
            }
        }
    }

    public static string? GetText()
    {
        try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; }
        catch { return null; }
    }
}
