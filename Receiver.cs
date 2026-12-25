using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// The A target receives client coordinates only. It does not read or move
// the global pointer, acquire mouse capture, or set keyboard focus.
internal sealed class Receiver : Form
{
    const int Motion = 0x200, Press = 0x201, Release = 0x202;
    const int ControlMessage = 0x8001, Counts = 0x8002, Position = 0x8003, Faults = 0x8004;
    const int ActiveState = 0x8005, Ready = 0x8006, OwnerSlot = -8;
    const int Radius = 40;
    readonly Process parent;
    readonly Timer lifetime = new Timer();
    Point pointer = new Point(210, 155);
    bool active, pressed, startedInside;
    int clicks, hits, errors;
    Point Target { get { return (hits & 1) == 0 ? new Point(105, 110) : new Point(315, 222); } }

    [DllImport("user32.dll")]
    static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
    [StructLayout(LayoutKind.Sequential)]
    struct Source { public uint device, origin; }
    [DllImport("user32.dll")]
    static extern bool GetCurrentInputMessageSource(out Source source);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    static extern IntPtr SetWindowLongPtr(IntPtr window, int slot, IntPtr value);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    static extern IntPtr GetWindowLongPtr(IntPtr window, int slot);
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr window, int id, IntPtr wParam, IntPtr lParam);

    static bool BelongsTo(IntPtr window, int pid)
    {
        uint actual;
        return GetWindowThreadProcessId(window, out actual) != 0 && actual == (uint)pid;
    }

    Receiver(Process ownerProcess, int x, int y)
    {
        parent = ownerProcess;
        Text = "双鼠标实验 · A";
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(x, y);
        ClientSize = new Size(420, 310);
        DoubleBuffered = true;
        BackColor = Color.FromArgb(247, 253, 252);
        lifetime.Interval = 400;
        lifetime.Tick += delegate { if (parent.HasExited) Close(); };
        lifetime.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) lifetime.Dispose();
        base.Dispose(disposing);
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x08000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            return cp;
        }
    }

    bool Inside(Point p)
    {
        Point t = Target;
        int dx = p.X - t.X, dy = p.Y - t.Y;
        return dx * dx + dy * dy <= Radius * Radius;
    }

    void Consume(int id, long keys, long packed)
    {
        // A posted WM_MOUSE* cannot by itself authenticate a sender. Reject
        // physical device input here; the controller also reconciles totals.
        Source src;
        Point p = new Point(unchecked((short)packed), unchecked((short)(packed >> 16)));
        if ((GetCurrentInputMessageSource(out src) && src.device != 0 && src.origin == 1) ||
            !ClientRectangle.Contains(p) || (keys != 0 && keys != 1) ||
            (id == Press && (pressed || keys != 1)) ||
            (id == Release && (!pressed || keys != 0)) ||
            (id == Motion && (keys == 1) != pressed))
        {
            errors++;
            return;
        }
        pointer = p;
        if (id == Press)
        {
            pressed = true;
            startedInside = Inside(p);
        }
        else if (id == Release)
        {
            pressed = false;
            clicks++;
            if (startedInside && Inside(p)) hits++;
            startedInside = false;
        }
        Invalidate();
    }

    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case 0x21: // WM_MOUSEACTIVATE
                if (active && ((m.LParam.ToInt64() >> 16) & 0xffff) == Press) errors++;
                m.Result = (IntPtr)4; // MA_NOACTIVATEANDEAT
                return;
            case ControlMessage:
                long command = m.WParam.ToInt64();
                if (command == 1)
                {
                    pointer = new Point(210, 155);
                    clicks = hits = errors = 0;
                    pressed = startedInside = false;
                    active = true;
                }
                else if (command == 0 || command == 2)
                {
                    if (active && pressed) errors++;
                    active = pressed = startedInside = false;
                    if (command == 2) BeginInvoke(new Action(Close));
                }
                else { m.Result = IntPtr.Zero; return; }
                Invalidate();
                m.Result = (IntPtr)1;
                return;
            case Counts: m.Result = (IntPtr)((clicks & 65535) | (hits << 16)); return;
            case Position: m.Result = (IntPtr)(pointer.X | (pointer.Y << 16)); return;
            case Faults: m.Result = (IntPtr)errors; return;
            case ActiveState: m.Result = active ? (IntPtr)1 : IntPtr.Zero; return;
            case Motion: case Press: case Release:
                if (active) Consume(m.Msg, m.WParam.ToInt64(), m.LParam.ToInt64());
                m.Result = IntPtr.Zero;
                return;
        }
        base.WndProc(ref m);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var heading = new Font("Microsoft YaHei UI", 16, FontStyle.Bold, GraphicsUnit.Pixel))
        using (var small = new Font("Microsoft YaHei UI", 14, FontStyle.Regular, GraphicsUnit.Pixel))
        using (var accent = new SolidBrush(Color.FromArgb(0, 124, 105)))
        using (var ink = new SolidBrush(Color.FromArgb(31, 69, 76)))
        using (var halo = new SolidBrush(Color.FromArgb(211, 245, 236)))
        using (var border = new Pen(Color.FromArgb(192, 225, 221)))
        using (var rim = new Pen(Color.White, 1.6f))
        using (var purple = new SolidBrush(Color.FromArgb(124, 50, 219)))
        using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            g.DrawString("A   我的鼠标", heading, accent, 17, 14);
            g.DrawString("已收  " + clicks + "      命中  " + hits, small, ink, 245, 16);
            g.DrawLine(border, 18, 49, 402, 49);
            Point t = Target;
            g.FillEllipse(halo, t.X - 47, t.Y - 47, 94, 94);
            var target = new Rectangle(t.X - Radius, t.Y - Radius, Radius * 2, Radius * 2);
            g.FillEllipse(accent, target);
            g.DrawString("点我", heading, Brushes.White, target, center);
            g.DrawString(active ? "移动紫色箭头，点击绿圆" : "紫色箭头由你控制", small, ink, 16, 275);
            int x = pointer.X, y = pointer.Y;
            Point[] arrow = { new Point(x,y), new Point(x+3,y+26), new Point(x+9,y+20),
                new Point(x+14,y+30), new Point(x+19,y+27), new Point(x+14,y+18), new Point(x+23,y+18) };
            g.FillPolygon(pressed ? Brushes.DarkOrange : purple, arrow);
            g.DrawPolygon(rim, arrow);
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        int pid, x, y;
        long owner = 0;
        if ((args.Length != 3 && args.Length != 4) ||
            (args.Length == 4 && !long.TryParse(args[3], out owner)) ||
            !int.TryParse(args[0], out pid) || pid <= 0 ||
            !int.TryParse(args[1], out x) || !int.TryParse(args[2], out y)) return 2;
        SetProcessDpiAwarenessContext((IntPtr)(-4));
        Application.EnableVisualStyles();
        IntPtr ownerHandle = new IntPtr(owner);
        if (owner != 0 && !BelongsTo(ownerHandle, pid)) return 4;
        Process parent;
        try { parent = Process.GetProcessById(pid); }
        catch (ArgumentException) { return 3; }
        using (parent)
        using (var form = new Receiver(parent, x, y))
        {
            if (parent.HasExited) return 3;
            if (args.Length == 4 && owner == 0)
            {
                // Force creation of a non-visible top-level HWND for IPC tests.
                form.FormClosed += delegate { Application.ExitThread(); };
                if (form.Handle == IntPtr.Zero) return 5;
                Application.Run();
                return 0;
            }
            if (owner != 0)
            {
                IntPtr receiver = form.Handle;
                if (!BelongsTo(ownerHandle, pid)) return 4;
                SetWindowLongPtr(receiver, OwnerSlot, ownerHandle);
                if (GetWindowLongPtr(receiver, OwnerSlot) != ownerHandle) return 5;
                form.Shown += delegate
                {
                    if (!BelongsTo(ownerHandle, pid) ||
                        GetWindowLongPtr(form.Handle, OwnerSlot) != ownerHandle ||
                        !PostMessage(ownerHandle, Ready, form.Handle, IntPtr.Zero)) form.Close();
                };
            }
            Application.Run(form);
        }
        return 0;
    }
}
