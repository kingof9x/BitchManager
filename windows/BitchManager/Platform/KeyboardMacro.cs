using System.Runtime.InteropServices;

namespace BitchManager.Platform;

/// <summary>
/// Sends keystrokes with SendInput (Windows stand-in for the Mac's CGEvent keystroke posting).
/// The Mac "cmd" modifier maps to Ctrl on Windows, since that is where Mac shortcuts live on a PC.
/// </summary>
public static class KeyboardMacro
{
    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public MOUSEINPUT mi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx, dy;
        public uint mouseData, dwFlags, time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk, wScan;
        public uint dwFlags, time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern short VkKeyScan(char ch);

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_UNICODE = 0x0004;
    private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;

    private const ushort VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_LWIN = 0x5B;

    private static readonly Dictionary<string, ushort> Named = new()
    {
        ["tab"] = 0x09, ["space"] = 0x20, ["delete"] = 0x08, ["backspace"] = 0x08, ["enter"] = 0x0D, ["return"] = 0x0D,
        ["escape"] = 0x1B, ["esc"] = 0x1B, ["left"] = 0x25, ["up"] = 0x26, ["right"] = 0x27, ["down"] = 0x28,
        ["home"] = 0x24, ["end"] = 0x23, ["pageup"] = 0x21, ["pagedown"] = 0x22, ["insert"] = 0x2D, ["del"] = 0x2E,
    };

    private static readonly HashSet<ushort> Extended = new() { 0x25, 0x26, 0x27, 0x28, 0x24, 0x23, 0x21, 0x22, 0x2D, 0x2E };

    private static INPUT Key(ushort vk, bool up) => new()
    {
        type = INPUT_KEYBOARD,
        u = new InputUnion { ki = new KEYBDINPUT { wVk = vk, dwFlags = (up ? KEYEVENTF_KEYUP : 0) | (Extended.Contains(vk) ? KEYEVENTF_EXTENDEDKEY : 0) } },
    };

    private static INPUT Unicode(char c, bool up) => new()
    {
        type = INPUT_KEYBOARD,
        u = new InputUnion { ki = new KEYBDINPUT { wScan = c, dwFlags = KEYEVENTF_UNICODE | (up ? KEYEVENTF_KEYUP : 0) } },
    };

    /// <summary>Returns true when the key was recognised as a named / virtual key, false when sent as Unicode text.</summary>
    public static bool Send(string key, bool cmd, bool shift, bool alt, bool ctrl, bool winKeyForCmd = false)
    {
        var clean = key.Trim().ToLowerInvariant();
        if (clean.Length == 0) return false;
        ushort? vk = null;
        if (Named.TryGetValue(clean, out var named)) vk = named;
        else if (clean.Length >= 2 && clean[0] == 'f' && int.TryParse(clean[1..], out var fn) && fn is >= 1 and <= 24) vk = (ushort)(0x70 + fn - 1);
        else if (clean.Length == 1)
        {
            var scan = VkKeyScan(clean[0]);
            if (scan != -1)
            {
                vk = (ushort)(scan & 0xFF);
                if ((scan & 0x100) != 0) shift = true;
            }
        }

        var mods = new List<ushort>();
        if (cmd) mods.Add(winKeyForCmd ? VK_LWIN : VK_CONTROL);
        if (ctrl && !(cmd && !winKeyForCmd)) mods.Add(VK_CONTROL);
        if (shift) mods.Add(VK_SHIFT);
        if (alt) mods.Add(VK_MENU);

        var inputs = new List<INPUT>();
        foreach (var m in mods) inputs.Add(Key(m, false));
        if (vk is { } v)
        {
            inputs.Add(Key(v, false));
            inputs.Add(Key(v, true));
        }
        else
        {
            foreach (var ch in key.Trim())
            {
                inputs.Add(Unicode(ch, false));
                inputs.Add(Unicode(ch, true));
            }
        }
        foreach (var m in Enumerable.Reverse(mods)) inputs.Add(Key(m, true));
        try { SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>()); } catch { }
        return vk != null;
    }
}
