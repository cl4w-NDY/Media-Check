using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MediaCheck {
    // Soft drop shadow for a window: a separate, click-through, per-pixel alpha window placed directly behind the target.
    // It follows the target's position, size, visibility, opacity and topmost state.
    internal sealed class DropShadow : IDisposable {
        readonly Form target;
        readonly ShadowWindow window = new ShadowWindow();
        readonly Timer timer = new Timer { Interval = 30 };
        readonly int margin, offsetY, radius;
        readonly double strength;
        Bitmap bitmap;
        IntPtr hBitmap = IntPtr.Zero, memoryDc = IntPtr.Zero, oldObject = IntPtr.Zero;
        Size contentSize = Size.Empty;
        bool disposed;

        internal DropShadow(Form target, int margin, int offsetY, double strength, int radius) {
            this.target = target; this.margin = margin; this.offsetY = offsetY; this.strength = strength; this.radius = radius;
            timer.Tick += delegate { Sync(); };
            timer.Start();
            target.FormClosed += delegate { Dispose(); };
            Sync();
        }

        Point lastLocation;
        Size lastSize = Size.Empty;
        int lastOpacity = -1;

        void Sync() {
            if (disposed || target.IsDisposed) { Dispose(); return; }
            bool visible = target.Visible && target.WindowState != FormWindowState.Minimized;
            if (!visible) { if (window.Visible) window.Hide(); return; }
            Size size = target.Size;
            int opacity = Math.Max(0, Math.Min(255, (int)Math.Round(255 * target.Opacity)));
            Point location = new Point(target.Left - margin, target.Top - margin + offsetY);
            // Touch the window only when something changed. Redrawing and re-stacking every tick caused the flicker.
            bool changed = !window.Visible || size != lastSize || location != lastLocation || opacity != lastOpacity;
            if (!changed) return;
            if (bitmap == null || contentSize != size) Render(size);
            lastSize = size; lastLocation = location; lastOpacity = opacity;
            bool wasVisible = window.Visible;
            Push(location, (byte)opacity);
            if (!wasVisible) window.Show();
            // Stack the shadow directly behind the target, but only when it appears or the topmost state changes.
            if (!wasVisible || window.TopMost != target.TopMost) {
                window.TopMost = target.TopMost;
                ShadowWindow.SetWindowPos(window.Handle, target.Handle, 0, 0, 0, 0, ShadowWindow.NoMove | ShadowWindow.NoSize | ShadowWindow.NoActivate);
            }
        }

        void Render(Size size) {
            ReleaseBitmap();
            contentSize = size;
            int width = size.Width + 2 * margin, height = size.Height + 2 * margin;
            bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap)) {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.Clear(Color.Transparent);
                // Concentric rounded rectangles, each a little larger than the one inside: stacked alpha gives a soft edge.
                int ringAlpha = Math.Max(1, (int)Math.Round(255 * strength / margin));
                using (var brush = new SolidBrush(Color.FromArgb(ringAlpha, 0, 0, 0))) {
                    for (int grow = margin; grow >= 1; grow--) {
                        Rectangle rect = new Rectangle(margin - grow, margin + offsetY - grow, size.Width + 2 * grow, size.Height + 2 * grow);
                        using (var path = RoundedRectangle(rect, radius + grow)) graphics.FillPath(brush, path);
                    }
                }
            }
            hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
            IntPtr screen = ShadowWindow.GetDC(IntPtr.Zero);
            memoryDc = ShadowWindow.CreateCompatibleDC(screen);
            ShadowWindow.ReleaseDC(IntPtr.Zero, screen);
            oldObject = ShadowWindow.SelectObject(memoryDc, hBitmap);
            window.Size = bitmap.Size;
        }

        void Push(Point location, byte opacity) {
            if (memoryDc == IntPtr.Zero) return;
            IntPtr screen = ShadowWindow.GetDC(IntPtr.Zero);
            try {
                var position = new ShadowWindow.PointStruct { X = location.X, Y = location.Y };
                var size = new ShadowWindow.SizeStruct { Width = bitmap.Width, Height = bitmap.Height };
                var source = new ShadowWindow.PointStruct { X = 0, Y = 0 };
                var blend = new ShadowWindow.BlendFunction { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = opacity, AlphaFormat = 1 };
                ShadowWindow.UpdateLayeredWindow(window.Handle, screen, ref position, ref size, memoryDc, ref source, 0, ref blend, 2);
            } finally { ShadowWindow.ReleaseDC(IntPtr.Zero, screen); }
        }

        void ReleaseBitmap() {
            if (memoryDc != IntPtr.Zero) {
                ShadowWindow.SelectObject(memoryDc, oldObject);
                ShadowWindow.DeleteDC(memoryDc); memoryDc = IntPtr.Zero;
            }
            if (hBitmap != IntPtr.Zero) { ShadowWindow.DeleteObject(hBitmap); hBitmap = IntPtr.Zero; }
            if (bitmap != null) { bitmap.Dispose(); bitmap = null; }
        }

        static GraphicsPath RoundedRectangle(Rectangle rect, int radius) {
            int diameter = Math.Max(1, radius * 2);
            var path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        public void Dispose() {
            if (disposed) return;
            disposed = true;
            timer.Stop(); timer.Dispose();
            ReleaseBitmap();
            window.Dispose();
        }

        // Layered, tool-style window that never takes focus and lets clicks pass through.
        sealed class ShadowWindow : Form {
            internal const int NoSize = 0x0001, NoMove = 0x0002, NoActivate = 0x0010;
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams {
                get {
                    var p = base.CreateParams;
                    p.ExStyle |= 0x00080000 /* layered */ | 0x80 /* toolwindow */ | 0x08000000 /* no activate */ | 0x20 /* transparent */;
                    return p;
                }
            }
            public ShadowWindow() {
                FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            }

            [StructLayout(LayoutKind.Sequential)] internal struct PointStruct { public int X, Y; }
            [StructLayout(LayoutKind.Sequential)] internal struct SizeStruct { public int Width, Height; }
            [StructLayout(LayoutKind.Sequential)] internal struct BlendFunction { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

            [DllImport("user32.dll")] internal static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref PointStruct pptDst, ref SizeStruct psize, IntPtr hdcSrc, ref PointStruct pptSrc, int crKey, ref BlendFunction pblend, int dwFlags);
            [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, int flags);
            [DllImport("user32.dll")] internal static extern IntPtr GetDC(IntPtr hwnd);
            [DllImport("user32.dll")] internal static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
            [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr hdc);
            [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr hdc);
            [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
            [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        }
    }
}
