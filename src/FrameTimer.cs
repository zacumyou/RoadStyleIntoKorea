using System.Diagnostics;

namespace RoadStyleIntoKorea {
    internal readonly struct FrameTimer {
        readonly long started;
        FrameTimer(long started) { this.started = started; }
        internal static FrameTimer StartNew() => new FrameTimer(Stopwatch.GetTimestamp());
        internal long ElapsedTicks => Stopwatch.GetTimestamp() - started;
        internal double Milliseconds => ElapsedTicks * (1000.0 / Stopwatch.Frequency);
    }
}
