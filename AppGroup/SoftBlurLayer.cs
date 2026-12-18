using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WinRT;

namespace AppGroup {
    internal sealed class SoftBlurLayer : IDisposable {
        private const int DWMWA_USE_HOSTBACKDROPBRUSH = 17;

        [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface ICompositorDesktopInterop {
            void CreateDesktopWindowTarget(IntPtr hwnd, int topmost, out IntPtr target);
        }

        private readonly IntPtr _hwnd;
        private Compositor? _compositor;
        private DesktopWindowTarget? _target;
        private SpriteVisual? _visual;
        private CompositionBackdropBrush? _brush;

        private SoftBlurLayer(IntPtr hwnd) {
            _hwnd = hwnd;
        }

        public static SoftBlurLayer? TryCreate(IntPtr hwnd) {
            if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return null;

            int enable = 1;
            if (NativeMethods.DwmSetWindowAttribute(hwnd, DWMWA_USE_HOSTBACKDROPBRUSH, ref enable, sizeof(int)) < 0)
                return null;

            var layer = new SoftBlurLayer(hwnd);
            try {
                layer.Attach();
                return layer;
            }
            catch (Exception ex) {
                System.Diagnostics.Debug.WriteLine($"Soft blur unavailable: {ex.Message}");
                layer.Dispose();
                return null;
            }
        }

        private void Attach() {
            _compositor = new Compositor();
            _brush = _compositor.CreateHostBackdropBrush();
            _visual = _compositor.CreateSpriteVisual();
            _visual.RelativeSizeAdjustment = Vector2.One;
            _visual.Brush = _brush;

            var interop = _compositor.As<ICompositorDesktopInterop>();
            interop.CreateDesktopWindowTarget(_hwnd, 0, out var ptr);
            try {
                _target = DesktopWindowTarget.FromAbi(ptr);
            }
            finally {
                Marshal.Release(ptr);
            }
            _target.Root = _visual;
        }

        public void SetStrength(int percent) {
            if (_visual != null)
                _visual.Opacity = Math.Clamp(percent, 0, 100) / 100f;
        }

        public void Dispose() {
            if (_target != null) _target.Root = null;
            _target?.Dispose();
            _visual?.Dispose();
            _brush?.Dispose();
            _compositor?.Dispose();
            _target = null;
            _visual = null;
            _brush = null;
            _compositor = null;
            int disable = 0;
            NativeMethods.DwmSetWindowAttribute(_hwnd, DWMWA_USE_HOSTBACKDROPBRUSH, ref disable, sizeof(int));
        }
    }
}
