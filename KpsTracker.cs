using System.Diagnostics;

namespace HitStream;

public sealed class KpsTracker
{
    private readonly Queue<double> _hits = new();
    private readonly object _gate = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    public int SessionPeakKps { get; private set; }
    public long SessionTotalHits { get; private set; }
    public int AllTimePeakKps { get; private set; }
    public long AllTimeTotalHits { get; private set; }

    public void InitializeAllTime(int peak, long total)
    {
        lock (_gate)
        {
            AllTimePeakKps = Math.Max(0, peak);
            AllTimeTotalHits = Math.Max(0, total);
        }
    }

    public void RecordHit()
    {
        double now = _clock.Elapsed.TotalSeconds;
        lock (_gate)
        {
            _hits.Enqueue(now);
            SessionTotalHits++;
            AllTimeTotalHits++;
            Prune(now);

            int kps = _hits.Count;
            if (kps > SessionPeakKps) SessionPeakKps = kps;
            if (kps > AllTimePeakKps) AllTimePeakKps = kps;
        }
    }

    public int GetCurrentKps()
    {
        double now = _clock.Elapsed.TotalSeconds;
        lock (_gate)
        {
            Prune(now);
            return _hits.Count;
        }
    }

    public void ResetSessionStats()
    {
        lock (_gate)
        {
            _hits.Clear();
            SessionPeakKps = 0;
            SessionTotalHits = 0;
        }
    }

    public void ResetAllTimeStats()
    {
        lock (_gate)
        {
            AllTimePeakKps = 0;
            AllTimeTotalHits = 0;
        }
    }

    private void Prune(double now)
    {
        double cutoff = now - 1.0;
        while (_hits.Count > 0 && _hits.Peek() < cutoff)
            _hits.Dequeue();
    }
}
