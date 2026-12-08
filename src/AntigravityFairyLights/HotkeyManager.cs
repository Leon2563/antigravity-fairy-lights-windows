using System;
using System.Collections.Generic;
using System.Windows.Interop;

namespace AntigravityFairyLights
{
    public enum HotkeyAction
    {
        Demo = 1,
        Repair = 2,
        Thinking = 3,
        Pass = 4,
        Strum = 5,
        ResetOff = 6
    }

    public sealed class HotkeyManager : IDisposable
    {
        private readonly IntPtr _hwnd;
        private readonly HwndSource _source;
        private readonly Action<HotkeyAction> _onAction;
        private readonly List<int> _registeredIds = new List<int>();
        private bool _disposed;

        private static readonly (HotkeyAction Action, uint Vk)[] Bindings =
        {
            (HotkeyAction.Demo, (uint)'D'),
            (HotkeyAction.Repair, (uint)'E'),
            (HotkeyAction.Thinking, (uint)'T'),
            (HotkeyAction.Pass, (uint)'G'),
            (HotkeyAction.Strum, (uint)'S'),
            (HotkeyAction.ResetOff, (uint)'R'),
        };

        public HotkeyManager(HwndSource source, Action<HotkeyAction> onAction)
        {
            _source = source;
            _hwnd = source.Handle;
            _onAction = onAction;
            _source.AddHook(WndProc);
        }

        public const uint RequiredModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_SHIFT;
        public bool IsRegistered => _registeredIds.Count > 0;

        public static bool IsSafeHotkeyModifiers(uint modifiers)
        {
            // Strictly forbid bare single-key or single-modifier global hotkeys
            uint stripped = modifiers & (NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_SHIFT);
            int count = 0;
            if ((stripped & NativeMethods.MOD_CONTROL) != 0) count++;
            if ((stripped & NativeMethods.MOD_ALT) != 0) count++;
            if ((stripped & NativeMethods.MOD_SHIFT) != 0) count++;
            return count >= 2;
        }

        public void RegisterAll()
        {
            UnregisterAll();
            const uint mods = RequiredModifiers | NativeMethods.MOD_NOREPEAT;
            if (!IsSafeHotkeyModifiers(mods)) return;

            foreach (var (action, vk) in Bindings)
            {
                int id = (int)action;
                if (NativeMethods.RegisterHotKey(_hwnd, id, mods, vk))
                {
                    _registeredIds.Add(id);
                }
            }
        }

        public void UnregisterAll()
        {
            foreach (int id in _registeredIds)
            {
                NativeMethods.UnregisterHotKey(_hwnd, id);
            }
            _registeredIds.Clear();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (Enum.IsDefined(typeof(HotkeyAction), id))
                {
                    _onAction((HotkeyAction)id);
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            UnregisterAll();
            _source.RemoveHook(WndProc);
        }
    }
}
