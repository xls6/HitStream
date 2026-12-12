using System.Diagnostics;
using System.Runtime.InteropServices;
using static Hitstream.NativeMethods;

namespace Hitstream;

public sealed class GlobalKeyboardHook : IDisposable
{
    private readonly LowLevelKeyboardProc _proc;
    private readonly HashSet<int> _pressed = new();
    private IntPtr _hookId;
    private bool _disposed;

    public event Action<int>? KeyDown;
    public event Action<int>? KeyUp;

    public GlobalKeyboardHook()
    {
        _proc = HookCallback;
        using var proc = Process.GetCurrentProcess();
        using var mod = proc.MainModule;
        IntPtr hMod = mod != null ? GetModuleHandle(mod.ModuleName) : IntPtr.Zero;
        _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, hMod, 0);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            int vk = Marshal.ReadInt32(lParam);

            if (msg is WM_KEYDOWN or WM_SYSKEYDOWN)
            {
                if (_pressed.Add(vk))
                    KeyDown?.Invoke(vk);
            }
            else if (msg is WM_KEYUP or WM_SYSKEYUP)
            {
                if (_pressed.Remove(vk))
                    KeyUp?.Invoke(vk);
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    public static string FormatKeyLabel(int vkCode) => vkCode switch
    {
        0x20 => "SPC",
        0x09 => "TAB",
        0x0D => "ENT",
        0x08 => "BSP",
        0x10 or 0xA0 => "LSH",
        0xA1 => "RSH",
        0x11 or 0xA2 => "LCT",
        0xA3 => "RCT",
        0x12 or 0xA4 => "LAL",
        0xA5 => "RAL",
        0xBA => ";",
        0xBB => "=",
        0xBC => ",",
        0xBD => "-",
        0xBE => ".",
        0xBF => "/",
        0xC0 => "`",
        0xDB => "[",
        0xDC => "\\",
        0xDD => "]",
        0xDE => "'",
        0x25 => "←",
        0x26 => "↑",
        0x27 => "→",
        0x28 => "↓",
        >= 0x30 and <= 0x39 => ((char)vkCode).ToString(),
        >= 0x41 and <= 0x5A => ((char)vkCode).ToString(),
        >= 0x60 and <= 0x69 => $"N{vkCode - 0x60}",
        >= 0x70 and <= 0x7B => $"F{vkCode - 0x6F}",
        _ => $"K{vkCode:X2}"
    };

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_hookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }
    }
}
