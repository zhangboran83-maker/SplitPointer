using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A small, non-activating desktop overlay. All calls run on its owning UI thread.
internal sealed class Marker : Form
{
    readonly bool user;
    readonly Point hot;
    static readonly Color KeyColor = Color.FromArgb(8, 9, 10);

    [DllImport("user32.dll", SetLastError=true)]
    static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y,
                                    int width, int height, uint flags);

    internal Marker(bool userA)
    {
        user = userA;
        hot = user ? new Point(2, 2) : new Point(23, 24);
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        ClientSize = new Size(70, 52);
        BackColor = TransparencyKey = KeyColor;
        DoubleBuffered = true;

        // Also exclude the actual sample point from the native window region.
        // WindowFromPoint can query another thread without sending WM_NCHITTEST.
        var area = new Region(ClientRectangle);
        int gap = user ? 0 : 9;
        area.Exclude(new Rectangle(hot.X-gap, hot.Y-gap, gap*2+1, gap*2+1));
        Region = area;
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            // WS_EX_NOACTIVATE | LAYERED | TOOLWINDOW | TRANSPARENT
            cp.ExStyle |= 0x080800A0;
            return cp;
        }
    }

    internal void Place(Point screenPoint)
    {
        int x = screenPoint.X - hot.X, y = screenPoint.Y - hot.Y;
        if (!Visible)
        {
            Location = new Point(x, y);
            Show();
        }
        // HWND_TOPMOST, SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER.
        if (!SetWindowPos(Handle, new IntPtr(-1), x, y, 0, 0, 0x51))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84) { m.Result = new IntPtr(-1); return; } // HTTRANSPARENT
        if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; }  // MA_NOACTIVATE
        base.WndProc(ref m);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        Color color = user ? Color.FromArgb(125, 48, 218) : Color.FromArgb(13, 95, 221);
        using (var fill = new SolidBrush(color))
        using (var border = new Pen(Color.White, 3) { LineJoin = LineJoin.Round })
        using (var type = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var align = new StringFormat { Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center })
        {
            if (user)
            {
                Point[] arrow = { hot, new Point(5, 33), new Point(12, 26),
                    new Point(18, 39), new Point(25, 36), new Point(18, 23), new Point(30, 22) };
                g.DrawPolygon(border, arrow);
                g.FillPolygon(fill, arrow);
            }
            else
            {
                var ring = new Rectangle(hot.X-18, hot.Y-18, 36, 36);
                border.Width = 6;
                g.DrawEllipse(border, ring);
                using (var stroke = new Pen(color, 3)) g.DrawEllipse(stroke, ring);
                border.Width = 3;
            }
            var label = new Rectangle(user ? 30 : 45, 3, 22, 22);
            g.DrawEllipse(border, label);
            g.FillEllipse(fill, label);
            g.DrawString(user ? "A" : "B", type, Brushes.White, label, align);
        }
    }
}
