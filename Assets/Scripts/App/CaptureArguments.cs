using System.Globalization;

namespace InfinityCreating.App
{
    /// <summary>
    /// Automated screenshots are opt-in and require both a valid time and a destination.
    /// double.TryParse(null, out value) writes zero to value, which must never be mistaken for
    /// an immediate capture request during a normal launch.
    /// </summary>
    public static class CaptureArguments
    {
        public static bool TryParse(string captureAt, string capturePath, out double timeMs)
        {
            timeMs = -1.0;
            if (string.IsNullOrWhiteSpace(captureAt)
                || string.IsNullOrWhiteSpace(capturePath))
                return false;
            if (!double.TryParse(captureAt, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double parsed))
                return false;
            timeMs = parsed;
            return true;
        }
    }
}
