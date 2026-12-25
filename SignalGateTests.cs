using System;

// Synthetic packets only. No windows, hooks or injected events.
internal static class SignalGateTests
{
    const uint Tag = 0x53504231u;
    const ulong High = 0xA500000000000000UL;
    static int checks;

    static void Expect(uint flags, ulong extra, Lane expected, uint tag = Tag)
    {
        Lane actual = SignalGate.Classify(flags, extra, tag);
        if (actual != expected)
            throw new InvalidOperationException(String.Format(
                "flags={0:X8} extra={1:X16} tag={2:X8}: expected {3}, got {4}",
                flags, extra, tag, expected, actual));
        checks++;
    }

    internal static int Main()
    {
        Expect(0, 0, Lane.Human);
        Expect(0, 42, Lane.Human);
        Expect(0, High | 42, Lane.Human);
        Expect(0, Tag, Lane.Unknown);
        Expect(0, High | Tag, Lane.Unknown);
        Expect(1, Tag, Lane.Program);
        Expect(1, High | Tag, Lane.Unknown);
        Expect(1, 0, Lane.Unknown);
        Expect(1, Tag + 1, Lane.Unknown);
        Expect(1, 0xF1234567u, Lane.Program, 0xF1234567u);
        Expect(1, 0xFFFFFFFFF1234567UL, Lane.Unknown, 0xF1234567u);
        Expect(0, 0, Lane.Unknown, 0);
        Expect(1, 0, Lane.Unknown, 0);
        Expect(1, Tag, Lane.Unknown, 0);
        Expect(1, 0xFF515780u, Lane.Unknown, 0xFF515780u);

        foreach (uint flags in new uint[] { 2, 3, 4, 5, 0x80000001u, uint.MaxValue })
        {
            Expect(flags, Tag, Lane.Unknown);
            Expect(flags, 0, Lane.Unknown);
        }
        for (uint id = 0; id < 256; id++)
        {
            uint promoted = 0xFF515700u | id;
            Expect(0, promoted, Lane.Unknown);
            Expect(0, High | promoted, Lane.Unknown);
            Expect(1, promoted, Lane.Unknown);
        }
        Expect(0, 0xFF5156FFu, Lane.Human);
        Expect(0, 0xFF515800u, Lane.Human);

        // Interleave all three origins. No previous classification may leak.
        for (int i = 0; i < 32; i++)
        {
            Expect(1, Tag, Lane.Program);
            Expect(0, 0, Lane.Human);
            Expect(3, Tag, Lane.Unknown);
            Expect(0, Tag, Lane.Unknown);
            Expect(0, 0xFF5157CCu, Lane.Unknown);
            Expect(0, 7, Lane.Human);
            Expect(1, Tag, Lane.Program);
        }
        Console.WriteLine("PASS: {0} synthetic mouse-source classifications.", checks);
        return 0;
    }
}
