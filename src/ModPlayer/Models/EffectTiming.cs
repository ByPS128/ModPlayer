namespace ModPlayer.Models;

/// <summary>
///     Effect timing selected by the loader. Exported MODs select the ProTracker rules when loaded again.
/// </summary>
internal sealed class EffectTiming
{
    internal static readonly EffectTiming ProTracker = new(false);
    internal static readonly EffectTiming Laxity = new(true);

    private readonly bool laxity;

    private EffectTiming(bool laxity)
    {
        this.laxity = laxity;
    }

    internal bool DeferNoteStart(int delay, bool hasNote) => laxity || delay > 0 || !hasNote;

    internal bool TriggerDelayedNote(bool hasNote) => laxity || hasNote;

    internal bool Retrigger(int interval, int tick, int speed, bool hasNote)
    {
        if (interval == 0)
        {
            return false;
        }

        if (tick == 0)
        {
            return !laxity && !hasNote;
        }

        var counter = laxity
            ? speed - tick
            : tick;
        return counter % interval == 0;
    }
}
