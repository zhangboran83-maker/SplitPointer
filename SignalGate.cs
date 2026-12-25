internal enum Lane { Human, Program, Unknown }

// Classify the low-level mouse hook packet before routing it. The tag
// distinguishes cooperating senders, but cannot authenticate an application.
internal static class SignalGate
{
    const uint Injected = 1; // LLMHF_INJECTED only, no lower-integrity flag.
    const uint SignatureMask = 0xFFFFFF00u;
    const uint PenOrTouch = 0xFF515700u; // MI_WP_SIGNATURE

    internal static Lane Classify(uint flags, ulong extra, uint tag)
    {
        // Zero is ordinary unmarked input. Never use it as a program tag.
        if (tag == 0 || (tag & SignatureMask) == PenOrTouch) return Lane.Unknown;
        // The Windows pen/touch promotion signature occupies bits 8..31.
        uint low = unchecked((uint)extra);
        if ((low & SignatureMask) == PenOrTouch) return Lane.Unknown;
        if (flags == 0) return low == tag ? Lane.Unknown : Lane.Human;
        // Preserve all bits for this comparison, including on x64.
        if (flags == Injected && extra == tag) return Lane.Program;
        return Lane.Unknown;
    }
}
