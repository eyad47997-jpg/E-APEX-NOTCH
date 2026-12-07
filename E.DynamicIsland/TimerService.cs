namespace E.DynamicIsland;

public sealed class TimerService(IslandState state)
{
    public event Action? Completed;
    private DateTimeOffset? _endsAt;
    private TimeSpan _pausedRemaining;

    public void Start(int minutes)
    {
        if (minutes is < 1 or > 120) throw new ArgumentOutOfRangeException(nameof(minutes));
        _pausedRemaining = TimeSpan.Zero;
        _endsAt = DateTimeOffset.Now.AddMinutes(minutes);
        state.TimerActive = true;
        state.TimerRunning = true;
        Tick();
    }

    public void PauseOrResume()
    {
        if (!state.TimerActive) return;
        if (state.TimerRunning)
        {
            _pausedRemaining = _endsAt.GetValueOrDefault() - DateTimeOffset.Now;
            _endsAt = null;
            state.TimerRunning = false;
        }
        else { _endsAt = DateTimeOffset.Now + _pausedRemaining; state.TimerRunning = true; }
        Tick();
    }

    public void Reset()
    {
        _endsAt = null; _pausedRemaining = TimeSpan.Zero;
        state.TimerRunning = false; state.TimerActive = false; state.TimerLabel = "00:00";
    }

    public void Tick()
    {
        if (!state.TimerActive) return;
        var remaining = state.TimerRunning ? _endsAt.GetValueOrDefault() - DateTimeOffset.Now : _pausedRemaining;
        if (remaining <= TimeSpan.Zero) { Reset(); Completed?.Invoke(); return; }
        state.TimerLabel = $"{(int)remaining.TotalMinutes:00}:{remaining.Seconds:00}";
    }
}
