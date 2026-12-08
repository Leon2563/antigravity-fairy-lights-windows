using System;
using System.Windows;
using System.Windows.Interop;

namespace AntigravityFairyLights
{
    public partial class OverlayWindow : Window
    {
        private readonly OverlayCanvas _canvas;
        private IntPtr _hwnd = IntPtr.Zero;
        private bool _isCurrentlyShown;
        private int _lastX, _lastY, _lastW, _lastH;

        public IntPtr Handle => _hwnd;
        public HwndSource? HwndSourceRef { get; private set; }
        public bool IsOverlayShown => _isCurrentlyShown;

        public OverlayWindow(PhysicsEngine engine)
        {
            InitializeComponent();
            _canvas = new OverlayCanvas(engine)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            RootGrid.Children.Add(_canvas);
            SourceInitialized += OnSourceInitialized;
        }

        private void OnSourceInitialized(object? sender, EventArgs e)
        {
            var helper = new WindowInteropHelper(this);
            _hwnd = helper.Handle;
            HwndSourceRef = HwndSource.FromHwnd(_hwnd);

            // 100% click-through, non-activating, hidden from Alt-Tab
            long exStyle = NativeMethods.GetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE);
            exStyle |= NativeMethods.WS_EX_TRANSPARENT
                     | NativeMethods.WS_EX_LAYERED
                     | NativeMethods.WS_EX_TOOLWINDOW
                     | NativeMethods.WS_EX_NOACTIVATE;
            NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWL_EXSTYLE, exStyle);
        }

        public void ApplyPlacement(OverlayPlacement placement)
        {
            if (_hwnd == IntPtr.Zero) return;

            if (!placement.IsVisible)
            {
                HideOverlay();
                return;
            }

            int x = (int)Math.Round(placement.FramePx.X);
            int y = (int)Math.Round(placement.FramePx.Y);
            int w = Math.Max(1, (int)Math.Round(placement.FramePx.Width));
            int h = Math.Max(1, (int)Math.Round(placement.FramePx.Height));

            bool movedOrResized = !_isCurrentlyShown
                || Math.Abs(x - _lastX) > 0
                || Math.Abs(y - _lastY) > 0
                || Math.Abs(w - _lastW) > 0
                || Math.Abs(h - _lastH) > 0;

            if (movedOrResized)
            {
                uint flags = NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW;
                NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_TOPMOST, x, y, w, h, flags);
                _lastX = x;
                _lastY = y;
                _lastW = w;
                _lastH = h;
                _isCurrentlyShown = true;
            }
        }

        public void HideOverlay()
        {
            if (_hwnd == IntPtr.Zero) return;
            NativeMethods.SetWindowPos(
                _hwnd,
                IntPtr.Zero,
                0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_HIDEWINDOW);
            _isCurrentlyShown = false;
        }

        public void Redraw()
        {
            if (_isCurrentlyShown)
            {
                _canvas.InvalidateVisual();
            }
        }
    }
}
