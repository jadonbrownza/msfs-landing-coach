using System.Runtime.InteropServices;

namespace MsfsLandingCoach;

internal static class PauseKeySender
{
    private const uint InputKeyboard = 1;
    private const uint KeyeventfKeyup = 0x0002;
    private const uint KeyeventfScancode = 0x0008;
    private const uint KeyeventfExtendedkey = 0x0001;

    public static bool Send(IReadOnlyList<string> keys)
    {
        var codes = keys.Select(VirtualKey).Where(code => code != 0).ToList();
        if (codes.Count == 0) codes.Add(0x50);
        var inputs = new List<Input>();
        foreach (var code in codes) inputs.Add(Key(code, false));
        for (var i = codes.Count - 1; i >= 0; i--) inputs.Add(Key(codes[i], true));
        return SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<Input>()) == inputs.Count;
    }

    private static Input Key(ushort virtualKey, bool up)
    {
        var scan = (ushort)MapVirtualKey(virtualKey, 0);
        var flags = KeyeventfScancode | (up ? KeyeventfKeyup : 0);
        if (virtualKey is 0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28 or 0x2D or 0x2E or 0x5B or 0x5C or 0xA3 or 0xA5)
            flags |= KeyeventfExtendedkey;
        return new Input
        {
            Type = InputKeyboard,
            Data = new InputUnion
            {
                Keyboard = new KeyboardInput
                {
                    VirtualKey = 0,
                    Scan = scan,
                    Flags = flags
                }
            }
        };
    }

    private static ushort VirtualKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return 0;
        var name = key.Trim();
        if (name.Length == 1)
        {
            var ch = char.ToUpperInvariant(name[0]);
            if (ch is >= 'A' and <= 'Z' or >= '0' and <= '9') return ch;
        }

        return name.ToUpperInvariant() switch
        {
            "PAUSE" => 0x13,
            "CTRL" or "CONTROL" or "LCTRL" => 0x11,
            "RCTRL" => 0xA3,
            "SHIFT" or "LSHIFT" => 0x10,
            "RSHIFT" => 0xA1,
            "ALT" or "LMENU" => 0x12,
            "RALT" or "RMENU" => 0xA5,
            "SPACE" or "SPACEBAR" => 0x20,
            "TAB" => 0x09,
            "ENTER" or "RETURN" => 0x0D,
            "ESC" or "ESCAPE" => 0x1B,
            _ => 0
        };
    }

    [DllImport("user32.dll")]
    private static extern uint SendInput(uint nInputs, Input[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }
}
