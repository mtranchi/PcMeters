namespace PcMeters.Core.Meters;

/// <summary>Turns on only after a value has stayed at or above its threshold long enough.</summary>
public class AlertTracker
{
    public bool Update(double percent_, int thresholdPercent_, TimeSpan sustain_, DateTime now_)
    {
        if (percent_ < thresholdPercent_)
        {
            overSince = null;
            return false;
        }

        overSince ??= now_;
        return now_ - overSince.Value >= sustain_;
    }

    private DateTime? overSince;
}
