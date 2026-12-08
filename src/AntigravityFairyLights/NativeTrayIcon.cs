using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace AntigravityFairyLights
{
    public sealed class TrayMenuItem
    {
        public int Id { get; }
        public string Text { get; }
        public bool IsSeparator { get; }
        public bool IsChecked { get; }
        public Action? OnClick { get; }

        private TrayMenuItem(int id, string text, bool isSeparator, bool isChecked, Action? onClick)
        {
            Id = id;
            Text = text;
            IsSeparator = isSeparator;
            IsChecked = isChecked;
            OnClick = onClick;
        }

        public static TrayMenuItem Separator() => new TrayMenuItem(0, string.Empty, true, false, null);
        public static TrayMenuItem Item(int id, string text, Action onClick, bool isChecked = false) =>
            new TrayMenuItem(id, text, false, isChecked, onClick);
    }

    /// <summary>
    /// Pure Win32 Shell_NotifyIconW + CreatePopupMenu + DIB HICON implementation.
    /// Zero dependency on System.Windows.Forms / System.Drawing / gdiplus.dll.
    /// </summary>
    public sealed class NativeTrayIcon : IDisposable
    {
        private readonly HwndSource _source;
        private readonly IntPtr _hwnd;
        private readonly uint _iconId = 1;
        private readonly Func<IReadOnlyList<TrayMenuItem>> _menuBuilder;
        private readonly Action _onDoubleClick;
        private IntPtr _activeIcon;
        private IntPtr _pausedIcon;
        private bool _added;
        private bool _disposed;

        public NativeTrayIcon(HwndSource source, Func<IReadOnlyList<TrayMenuItem>> menuBuilder, Action onDoubleClick)
        {
            _source = source;
            _hwnd = source.Handle;
            _menuBuilder = menuBuilder;
            _onDoubleClick = onDoubleClick;

            _activeIcon = CreateFestiveTreeHIcon(active: true);
            _pausedIcon = CreateFestiveTreeHIcon(active: false);

            _source.AddHook(WndProc);
            AddOrUpdate(active: true, tooltip: "Antigravity Fairy Lights - 已开启（双击暂停）");
        }

        public void Update(bool active, string tooltip)
        {
            if (_disposed) return;
            AddOrUpdate(active, tooltip);
        }

        private void AddOrUpdate(bool active, string tooltip)
        {
            var data = new NativeMethods.NOTIFYICONDATA
            {
                cbSize = (uint)Marshal.SizeOf<NativeMethods.NOTIFYICONDATA>(),
                hWnd = _hwnd,
                uID = _iconId,
                uFlags = NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP,
                uCallbackMessage = NativeMethods.WM_TRAYICON,
                hIcon = active ? _activeIcon : _pausedIcon,
                szTip = tooltip.Length > 127 ? tooltip.Substring(0, 127) : tooltip,
                szInfo = string.Empty,
                szInfoTitle = string.Empty
            };

            uint msg = _added ? NativeMethods.NIM_MODIFY : NativeMethods.NIM_ADD;
            if (NativeMethods.Shell_NotifyIconW(msg, ref data))
            {
                _added = true;
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_TRAYICON)
            {
                int mouseMsg = lParam.ToInt32() & 0xFFFF;
                if (mouseMsg == NativeMethods.WM_LBUTTONDBLCLK)
                {
                    _onDoubleClick();
                    handled = true;
                }
                else if (mouseMsg == NativeMethods.WM_RBUTTONUP)
                {
                    ShowContextMenu();
                    handled = true;
                }
            }
            return IntPtr.Zero;
        }

        private void ShowContextMenu()
        {
            var items = _menuBuilder();
            IntPtr hMenu = NativeMethods.CreatePopupMenu();
            if (hMenu == IntPtr.Zero) return;

            var actionMap = new Dictionary<int, Action>();
            try
            {
                foreach (var item in items)
                {
                    if (item.IsSeparator)
                    {
                        NativeMethods.AppendMenuW(hMenu, NativeMethods.MF_SEPARATOR, UIntPtr.Zero, null);
                    }
                    else
                    {
                        uint flags = NativeMethods.MF_STRING | (item.IsChecked ? NativeMethods.MF_CHECKED : 0u);
                        NativeMethods.AppendMenuW(hMenu, flags, (UIntPtr)(uint)item.Id, item.Text);
                        if (item.OnClick != null) actionMap[item.Id] = item.OnClick;
                    }
                }

                NativeMethods.GetCursorPos(out var pt);
                NativeMethods.SetForegroundWindow(_hwnd);
                uint selected = NativeMethods.TrackPopupMenuEx(
                    hMenu,
                    NativeMethods.TPM_LEFTALIGN | NativeMethods.TPM_BOTTOMALIGN | NativeMethods.TPM_RETURNCMD | NativeMethods.TPM_RIGHTBUTTON,
                    pt.X,
                    pt.Y,
                    _hwnd,
                    IntPtr.Zero);
                NativeMethods.PostMessageW(_hwnd, NativeMethods.WM_NULL, IntPtr.Zero, IntPtr.Zero);

                if (selected != 0 && actionMap.TryGetValue((int)selected, out var action))
                {
                    action();
                }
            }
            finally
            {
                NativeMethods.DestroyMenu(hMenu);
            }
        }

        private static IntPtr CreateFestiveTreeHIcon(bool active)
        {
            const int size = 32;
            var pixels = new uint[size * size];

            uint treeFill = active ? Argb(255, 22, 146, 94) : Argb(210, 110, 120, 125);
            uint treeEdge = active ? Argb(255, 12, 86, 54) : Argb(210, 70, 76, 80);
            uint trunkCol = Argb(255, 118, 76, 42);

            // Rasterize 3-tier pine tree + trunk directly into 32x32 BGRA buffer
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    double fx = x + 0.5;
                    double fy = y + 0.5;
                    bool inTree =
                        InTriangle(fx, fy, 16, 3, 26, 13, 6, 13) ||
                        InTriangle(fx, fy, 16, 9, 28, 22, 4, 22) ||
                        InTriangle(fx, fy, 16, 16, 29, 27, 3, 27);

                    if (inTree)
                    {
                        bool onEdge =
                            !InTriangle(fx - 1, fy, 16, 3, 26, 13, 6, 13) && !InTriangle(fx - 1, fy, 16, 9, 28, 22, 4, 22) && !InTriangle(fx - 1, fy, 16, 16, 29, 27, 3, 27);
                        pixels[y * size + x] = onEdge ? treeEdge : treeFill;
                    }
                    else if (fx >= 13.5 && fx <= 18.5 && fy >= 27.0 && fy <= 31.0)
                    {
                        pixels[y * size + x] = trunkCol;
                    }
                }
            }

            if (active)
            {
                DrawDisc(pixels, size, 16.0, 3.5, 2.8, Argb(255, 255, 214, 92));
                DrawDisc(pixels, size, 13.0, 12.0, 2.2, Argb(255, 255, 92, 108));
                DrawDisc(pixels, size, 19.0, 15.0, 2.2, Argb(255, 124, 212, 255));
                DrawDisc(pixels, size, 11.0, 20.0, 2.3, Argb(255, 255, 202, 100));
                DrawDisc(pixels, size, 20.0, 23.0, 2.3, Argb(255, 255, 240, 194));
                DrawDisc(pixels, size, 15.0, 24.0, 2.0, Argb(255, 255, 92, 108));
            }
            else
            {
                DrawDisc(pixels, size, 16.0, 3.5, 2.2, Argb(210, 185, 185, 185));
            }

            var bmi = new NativeMethods.BITMAPINFO
            {
                bmiHeader = new NativeMethods.BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<NativeMethods.BITMAPINFOHEADER>(),
                    biWidth = size,
                    biHeight = -size, // top-down DIB
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = 0 // BI_RGB
                }
            };

            IntPtr hbmColor = NativeMethods.CreateDIBSection(IntPtr.Zero, ref bmi, 0, out IntPtr bitsPtr, IntPtr.Zero, 0);
            IntPtr hbmMask = NativeMethods.CreateBitmap(size, size, 1, 1, IntPtr.Zero);
            try
            {
                if (hbmColor != IntPtr.Zero && bitsPtr != IntPtr.Zero)
                {
                    var raw = new int[pixels.Length];
                    Buffer.BlockCopy(pixels, 0, raw, 0, pixels.Length * 4);
                    Marshal.Copy(raw, 0, bitsPtr, raw.Length);
                }

                var info = new NativeMethods.ICONINFO
                {
                    fIcon = true,
                    hbmColor = hbmColor,
                    hbmMask = hbmMask
                };
                return NativeMethods.CreateIconIndirect(ref info);
            }
            finally
            {
                if (hbmColor != IntPtr.Zero) NativeMethods.DeleteObject(hbmColor);
                if (hbmMask != IntPtr.Zero) NativeMethods.DeleteObject(hbmMask);
            }
        }

        private static uint Argb(byte a, byte r, byte g, byte b) =>
            ((uint)a << 24) | ((uint)r << 16) | ((uint)g << 8) | b;

        private static bool InTriangle(double px, double py, double x1, double y1, double x2, double y2, double x3, double y3)
        {
            double d1 = (px - x2) * (y1 - y2) - (x1 - x2) * (py - y2);
            double d2 = (px - x3) * (y2 - y3) - (x2 - x3) * (py - y3);
            double d3 = (px - x1) * (y3 - y1) - (x3 - x1) * (py - y1);
            bool hasNeg = (d1 < 0) || (d2 < 0) || (d3 < 0);
            bool hasPos = (d1 > 0) || (d2 > 0) || (d3 > 0);
            return !(hasNeg && hasPos);
        }

        private static void DrawDisc(uint[] pixels, int size, double cx, double cy, double r, uint argb)
        {
            int minX = Math.Max(0, (int)Math.Floor(cx - r));
            int maxX = Math.Min(size - 1, (int)Math.Ceiling(cx + r));
            int minY = Math.Max(0, (int)Math.Floor(cy - r));
            int maxY = Math.Min(size - 1, (int)Math.Ceiling(cy + r));
            double r2 = r * r;
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    double dx = (x + 0.5) - cx;
                    double dy = (y + 0.5) - cy;
                    if (dx * dx + dy * dy <= r2)
                    {
                        pixels[y * size + x] = argb;
                    }
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _source.RemoveHook(WndProc);
            if (_added)
            {
                var data = new NativeMethods.NOTIFYICONDATA
                {
                    cbSize = (uint)Marshal.SizeOf<NativeMethods.NOTIFYICONDATA>(),
                    hWnd = _hwnd,
                    uID = _iconId
                };
                NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_DELETE, ref data);
                _added = false;
            }
            if (_activeIcon != IntPtr.Zero) { NativeMethods.DestroyIcon(_activeIcon); _activeIcon = IntPtr.Zero; }
            if (_pausedIcon != IntPtr.Zero) { NativeMethods.DestroyIcon(_pausedIcon); _pausedIcon = IntPtr.Zero; }
        }
    }
}
