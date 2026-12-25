using System;
using System.Drawing;
using System.IO;

// All cases stop before inspecting a live process, window or display.
internal static class AgentTargetTests
{
    static int checks;
    static void Check(bool ok)
    {
        if (!ok) throw new InvalidOperationException("Failed case " + (checks + 1));
        checks++;
    }

    static void Reject(string reason, params string[] args)
    {
        TextWriter old = Console.Out;
        using (var output = new StringWriter())
        {
            int code;
            try
            {
                Console.SetOut(output);
                code = AgentTarget.Inspect(args);
            }
            finally { Console.SetOut(old); }
            Check(code != 0 && output.ToString() ==
                "{\"ok\":false,\"error\":\"" + reason + "\"}" + Environment.NewLine);
        }
    }

    public static int Main()
    {
        Reject("invalid_arguments", null);
        Reject("invalid_arguments");
        Reject("invalid_arguments", "at", "25");
        Reject("invalid_arguments", "windows", "xyz", "other");
        Reject("invalid_arguments", "other", "1");
        Reject("invalid_coordinates", "at", "-1920", "9999999999999");
        Reject("invalid_coordinates", "at", "8.1", "4");
        foreach (string s in new string[] { "0", "-1", "0x80", "4294967296", "1 ", "", null })
            Reject("invalid_handle", "window", s);
        foreach (string s in new string[] { "", "  ", "fake.EXE", "*", "a/b", @"a\b", "x\ny", null })
            Reject("invalid_process", "windows", s);
        Check(!AgentTarget.Matches(IntPtr.Zero, 123, Point.Empty));
        Check(!AgentTarget.Matches((IntPtr)123, 0, Point.Empty));
        string result = AgentTarget.Format((IntPtr)123, 42, "例\"\\\n",
            new Rectangle(-1910, -80, 1010, 800), new Rectangle(-1900, -50, 990, 760));
        Check(result == "{\"ok\":true,\"hwnd\":123,\"pid\":42,\"process\":\"\\u4f8b\\\"\\\\\\u000a\"," +
            "\"left\":-1910,\"top\":-80,\"width\":1010,\"height\":800," +
            "\"clientLeft\":-1900,\"clientTop\":-50,\"clientWidth\":990,\"clientHeight\":760}");
        Console.WriteLine("PASS: {0} offline target checks.", checks);
        return 0;
    }
}
