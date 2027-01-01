namespace VolFix.Core;

public enum WriteReason { Resend, Correct }

public readonly record struct VolumeWrite(int Target, WriteReason Reason);

/// <summary>
/// Policy for one default audio endpoint. All timestamps are monotonic milliseconds.
/// The caller owns the player and applies commands only to this same endpoint.
/// </summary>
public sealed class RepairPolicy
{
    private const int GestureMs = 2500;
    private const int SettleMs = 300;
    private const int FeedbackCooldownMs = 15000;

    private long? quietSince;
    private bool yielding;
    private long expires = -1;
    private long? resendAt;
    private long? correctAt;
    private int target;
    private Guid targetContext;
    private (Guid Context, long Until)? lastFeedback;
    private (long Time, int Level, Guid Context)? lastResend;
    private readonly Dictionary<int, long> recentLevels = new();

    public bool CardVisible { get; private set; }

    public bool UpdatePlayback(long now, bool otherPlaying, int resumeDelayMs)
    {
        if (otherPlaying)
        {
            quietSince = null;
            yielding = true;
            CardVisible = false;
            Cancel();
        }
        else
        {
            quietSince ??= now;
            if (!yielding || now - quietSince >= resumeDelayMs)
            {
                yielding = false;
                CardVisible = true;
            }
        }
        return CardVisible;
    }

    public void Cancel()
    {
        lastFeedback = null;
        ClearGesture();
    }

    private void ClearGesture()
    {
        expires = -1;
        resendAt = correctAt = null;
        recentLevels.Clear();
        lastResend = null;
    }

    public void VolumeChanged(long now, int previous, int value, bool muted, Guid context)
    {
        if (muted)
        {
            Cancel();
            return;
        }
        if (previous == value) return;
        if (now > expires) ClearGesture();

        // A brief fluctuation after a resend may settle back without a write.
        if (lastResend is { } sent && now - sent.Time <= SettleMs && value == sent.Level
            && context != Guid.Empty && context != sent.Context && context == targetContext)
        {
            lastFeedback = (context, now + FeedbackCooldownMs);
            ClearGesture();
            return;
        }

        // Event contexts are opaque. Only infer feedback from a different caller
        // returning to a level recently visited in this endpoint's gesture.
        if (context != Guid.Empty && context != targetContext &&
            recentLevels.TryGetValue(value, out long seen) && now - seen <= GestureMs)
        {
            lastFeedback = (context, now + FeedbackCooldownMs);
            resendAt = null;
            // A second control may have deliberately lowered the volume.
            if (value > target) correctAt = now + SettleMs;
            else ClearGesture();
            return;
        }

        // A different input control can look like feedback. Never blacklist it for the session.
        bool repeatedFeedback = lastFeedback is { } feedback && context == feedback.Context && now < feedback.Until;
        if (repeatedFeedback || (context == Guid.Empty && Math.Abs(value - previous) != 2))
        {
            ClearGesture();
            return;
        }

        lastFeedback = null;
        if (context != targetContext || correctAt.HasValue) recentLevels.Clear();
        recentLevels[previous] = now;
        targetContext = context;
        target = value;
        correctAt = null;
        expires = now + GestureMs;
        resendAt = now + SettleMs;
    }

    public VolumeWrite? TakeWrite(long now, int current, bool muted, bool oursSelected)
    {
        if (muted)
        {
            Cancel();
            return null;
        }
        if (now > expires + SettleMs)
        {
            ClearGesture();
            return null;
        }
        if (!CardVisible || !oursSelected) return null;

        if (correctAt is long due)
        {
            if (now < due) return null;
            ClearGesture();
            return current > target ? new VolumeWrite(target, WriteReason.Correct) : null;
        }
        if (resendAt is null || now < resendAt || now > expires || current != target) return null;
        resendAt = null;
        lastResend = (now, target, targetContext);
        return new VolumeWrite(target, WriteReason.Resend);
    }
}
