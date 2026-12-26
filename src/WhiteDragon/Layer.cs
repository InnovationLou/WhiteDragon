using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WhiteDragon;

// A 32-bit premultiplied DIB, updated without a color key. Windows hit-tests
// the alpha channel. The overlaid particles have their own input-transparent HWND.
internal class AlphaWindow : Form
{
    const int Layered = 0x80000, ToolWindow = 0x80, NoActivate = 0x08000000, Transparent = 0x20;
    bool passive;
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int index, int style);
    internal void SetPassive(bool value)
    {
        if (passive == value)
            return;
        passive = value;
        if (!IsHandleCreated)
            return;
        int style = GetWindowLong(Handle, -20);
        SetWindowLong(Handle, -20, value ? style | Transparent : style & ~Transparent);
    }
    IntPtr dc, dib, oldDib;
    Bitmap? image;
    Graphics? canvas;
    int span, tall;
    [StructLayout(LayoutKind.Sequential)]
    struct Header
    {
        public int size, width, height;
        public ushort planes, bpp;
        public int compression, imageSize, xp, yp, colors, important;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct Blend
    {
        public byte op, flags, alpha, format;
    }

    [DllImport("gdi32.dll", SetLastError = true)] static extern IntPtr CreateCompatibleDC(IntPtr source);
    [DllImport("gdi32.dll", SetLastError = true)] static extern IntPtr CreateDIBSection(IntPtr hdc, ref Header info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UpdateLayeredWindow(
        IntPtr window, IntPtr target, ref Point to, ref Size size, IntPtr source, ref Point from, int key, ref Blend blend, int flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr order, int x, int y, int cx, int cy, int flags);

    internal AlphaWindow(bool passive)
    {
        this.passive = passive;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        MaximizeBox = false;
        MinimizeBox = false;
        SetStyle(ControlStyles.Opaque | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        SetStyle(ControlStyles.StandardDoubleClick | ControlStyles.StandardClick, true);
        Bounds = new Rectangle(-12000, -12000, 1, 1);
        Text = passive ? "WhiteDragon · 星光" : Program.Title;
    }
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= Layered | ToolWindow | NoActivate | (passive ? Transparent : 0);
            return p;
        }
    }
    protected override bool ShowWithoutActivation
    {
        get
        {
            return true;
        }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21)
        {
            m.Result = (IntPtr)3;
            return;
        } // MA_NOACTIVATE
        if (passive && m.Msg == 0x84)
        {
            m.Result = (IntPtr)(-1);
            return;
        }
        base.WndProc(ref m);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
    }
    protected override void OnPaint(PaintEventArgs e)
    {
    }
    internal void Above(bool enabled)
    {
        TopMost = enabled;
        if (IsHandleCreated)
            SetWindowPos(Handle, (IntPtr)(enabled ? -1 : -2), 0, 0, 0, 0, 0x13);
    }
    // An owned overlay can change the native z-order without updating the
    // managed TopMost property. Restore it only if the styles disagree.
    internal void EnsurePin(bool expected)
    {
        if (!IsHandleCreated || ((GetWindowLong(Handle, -20) & 8) != 0) == expected)
            return;
        if (expected)
            SetWindowPos(Handle, (IntPtr)(-2), 0, 0, 0, 0, 0x13);
        Above(expected);
    }
    internal Graphics Begin(int w, int h)
    {
        if (canvas == null || w != span || h != tall)
        {
            Release();
            span = w;
            tall = h;
            Header header = new Header { size = 40, width = w, height = -h, planes = 1, bpp = 32 };
            IntPtr ptr;
            dc = CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero)
                throw new Win32Exception();
            dib = CreateDIBSection(dc, ref header, 0, out ptr, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero || ptr == IntPtr.Zero)
                throw new Win32Exception();
            oldDib = SelectObject(dc, dib);
            image = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, ptr);
            canvas = Graphics.FromImage(image);
            canvas.PageUnit = GraphicsUnit.Pixel;
            canvas.SmoothingMode = SmoothingMode.AntiAlias;
            canvas.PixelOffsetMode = PixelOffsetMode.HighQuality;
            canvas.InterpolationMode = InterpolationMode.HighQualityBicubic;
            canvas.CompositingQuality = CompositingQuality.HighSpeed;
        }
        canvas.ResetTransform();
        canvas.Clear(Color.Transparent);
        return canvas;
    }
    internal void SendPixels(int x, int y, int opacity = 100)
    {
        canvas!.Flush(FlushIntention.Sync);
        Point dst = new Point(x, y), src = Point.Empty;
        Size dimensions = new Size(span, tall);
        Blend b = new Blend { alpha = (byte)Math.Round(opacity * 2.55), format = 1 };
        if (!UpdateLayeredWindow(Handle, IntPtr.Zero, ref dst, ref dimensions, dc, ref src, 0, ref b, 2))
            throw new Win32Exception();
    }
    void Release()
    {
        if (canvas != null)
            canvas.Dispose();
        canvas = null;
        if (image != null)
            image.Dispose();
        image = null;
        if (oldDib != IntPtr.Zero && dc != IntPtr.Zero)
            SelectObject(dc, oldDib);
        if (dib != IntPtr.Zero)
            DeleteObject(dib);
        if (dc != IntPtr.Zero)
            DeleteDC(dc);
        oldDib = dib = dc = IntPtr.Zero;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            Release();
        base.Dispose(disposing);
    }
}
