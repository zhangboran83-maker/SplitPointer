using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

// Read-only target lookup. Call from a per-monitor DPI-aware process.
internal static class AgentTarget
{
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p, uint flags);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Point point);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, uint attr, out int value, int bytes);
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    static bool Live(IntPtr root, int pid)
    {
        int cloaked;
        return root != IntPtr.Zero && pid > 0 && IsWindow(root) &&
               Desk.Root(root) == root && Native.Belongs(root, pid) &&
               Desk.IsWindowVisible(root) && !Desk.IsIconic(root) &&
               DwmGetWindowAttribute(root, 14, out cloaked, 4) == 0 && cloaked == 0;
    }

    internal static bool Matches(IntPtr root, int pid, Point point)
    {
        // MONITOR_DEFAULTTONULL also rejects gaps between offset monitors.
        return Live(root, pid) && MonitorFromPoint(point, 0) != IntPtr.Zero &&
               Desk.At(point) == root && Native.Belongs(root, pid);
    }

    static string Escape(string name)
    {
        var output = new StringBuilder();
        foreach (char c in name)
        {
            if (c == '"' || c == '\\') output.Append('\\').Append(c);
            else if (c < 32 || c > 126) output.Append("\\u").Append(((int)c).ToString("x4", Inv));
            else output.Append(c);
        }
        return output.ToString();
    }

    internal static string Format(IntPtr root, int pid, string process, Rectangle frame, Rectangle client)
    {
        return string.Format(Inv,
            "{{\"ok\":true,\"hwnd\":{0},\"pid\":{1},\"process\":\"{2}\"," +
            "\"left\":{3},\"top\":{4},\"width\":{5},\"height\":{6}," +
            "\"clientLeft\":{7},\"clientTop\":{8},\"clientWidth\":{9},\"clientHeight\":{10}}}",
            root.ToInt64(), pid, Escape(process), frame.Left, frame.Top, frame.Width, frame.Height,
            client.Left, client.Top, client.Width, client.Height);
    }

    static string Snapshot(IntPtr root, Point? point, string requestedName)
    {
        uint raw;
        if (root == IntPtr.Zero || Native.GetWindowThreadProcessId(root, out raw) == 0 ||
            raw > int.MaxValue) return null;
        int pid = (int)raw;
        if (!Live(root, pid)) return null;
        string name;
        try
        {
            using (var p = Process.GetProcessById(pid)) name = p.ProcessName;
        }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
        catch (System.ComponentModel.Win32Exception) { return null; }
        if (requestedName != null && !string.Equals(requestedName, name, StringComparison.OrdinalIgnoreCase))
            return null;
        Desk.Rect frame, client;
        if (!Desk.GetWindowRect(root, out frame) || !Desk.GetClientRect(root, out client) ||
            frame.right <= frame.left || frame.bottom <= frame.top) return null;
        Point a = new Point(client.left, client.top), b = new Point(client.right, client.bottom);
        if (!ClientToScreen(root, ref a) || !ClientToScreen(root, ref b)) return null;
        // A mirrored (RTL) client area can reverse the two screen x coordinates.
        var area = Rectangle.FromLTRB(Math.Min(a.X,b.X), Math.Min(a.Y,b.Y),
                                      Math.Max(a.X,b.X), Math.Max(a.Y,b.Y));
        if (!(point.HasValue ? Matches(root, pid, point.Value) : Live(root, pid))) return null;
        return Format(root, pid, name, frame.Area, area);
    }

    static int Fail(string code)
    {
        Console.WriteLine("{\"ok\":false,\"error\":\"" + code + "\"}");
        return 1;
    }

    static bool ProcessName(string s)
    {
        return !string.IsNullOrWhiteSpace(s) && s.Length <= 255 &&
               !s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
               s.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) < 0;
    }

    internal static int Inspect(string[] args)
    {
        if (args == null || args.Length < 2) return Fail("invalid_arguments");
        try
        {
            string result;
            if (args[0] == "at" && args.Length == 3)
            {
                int x, y;
                if (!int.TryParse(args[1], NumberStyles.AllowLeadingSign, Inv, out x) ||
                    !int.TryParse(args[2], NumberStyles.AllowLeadingSign, Inv, out y))
                    return Fail("invalid_coordinates");
                Point p = new Point(x,y);
                if (MonitorFromPoint(p, 0) == IntPtr.Zero) return Fail("outside_display");
                result = Snapshot(Desk.At(p), p, null);
            }
            else if (args[0] == "window" && args.Length == 2)
            {
                long value;
                if (!long.TryParse(args[1], NumberStyles.None, Inv, out value) || value <= 0 ||
                    value > uint.MaxValue) return Fail("invalid_handle");
                IntPtr h = new IntPtr(value);
                if (!IsWindow(h)) return Fail("window_not_found");
                result = Snapshot(Desk.Root(h), null, null);
            }
            else if (args[0] == "windows" && args.Length == 2)
            {
                if (!ProcessName(args[1])) return Fail("invalid_process");
                var ids = new HashSet<uint>();
                foreach (Process p in Process.GetProcessesByName(args[1]))
                    using (p) ids.Add((uint)p.Id);
                var rows = new List<string>();
                if (ids.Count != 0 && !Native.EnumWindows(delegate(IntPtr h, IntPtr unused)
                {
                    uint pid;
                    if (Native.GetWindowThreadProcessId(h, out pid) != 0 && ids.Contains(pid))
                    {
                        string row = Snapshot(h, null, args[1]);
                        if (row != null) rows.Add(row);
                    }
                    return true;
                }, IntPtr.Zero)) return Fail("enumeration_failed");
                result = "{\"ok\":true,\"windows\":[" + string.Join(",", rows) + "]}";
            }
            else return Fail("invalid_arguments");
            if (result == null) return Fail("window_unavailable");
            Console.WriteLine(result);
            return 0;
        }
        catch (System.ComponentModel.Win32Exception) { return Fail("lookup_failed"); }
        catch (InvalidOperationException) { return Fail("lookup_failed"); }
        catch (ArgumentException) { return Fail("invalid_arguments"); }
    }
}
