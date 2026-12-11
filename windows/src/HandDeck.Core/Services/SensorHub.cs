namespace HandDeck.Core.Services;

/// <summary>
/// Udostępnia jeden fizyczny <see cref="ISensorService"/> wielu odbiorcom (serwer sieciowy, okno Dashboard).
/// Czujniki pracują tylko wtedy, gdy co najmniej jeden odbiorca ich potrzebuje, z najkrótszym żądanym interwałem.
/// </summary>
public sealed class SensorHub : IDisposable
{
    private readonly ISensorService _inner;
    private readonly object _lock = new();
    private readonly List<Lease> _active = [];
    private int _runningInterval;

    public SensorHub(ISensorService inner) => _inner = inner;

    public ISensorService CreateLease() => new Lease(this);

    private void Reevaluate()
    {
        lock (_lock)
        {
            if (_active.Count == 0)
            {
                if (_runningInterval != 0) { _inner.Stop(); _runningInterval = 0; }
                return;
            }
            var interval = _active.Min(l => l.Interval);
            if (interval == _runningInterval) return;
            if (_runningInterval != 0) _inner.Stop();
            _inner.Start(interval);
            _runningInterval = interval;
        }
    }

    public bool IsRunning
    {
        get { lock (_lock) return _runningInterval != 0; }
    }

    public void Dispose()
    {
        lock (_lock) { _active.Clear(); _inner.Stop(); _runningInterval = 0; }
        _inner.Dispose();
    }

    private sealed class Lease : ISensorService
    {
        private readonly SensorHub _hub;
        private volatile bool _on;

        public Lease(SensorHub hub)
        {
            _hub = hub;
            hub._inner.Updated += OnInner;
        }

        public int Interval { get; private set; } = 1000;
        public Protocol.StatsSnapshot? Latest => _hub._inner.Latest;
        public event Action<Protocol.StatsSnapshot>? Updated;

        private void OnInner(Protocol.StatsSnapshot s)
        {
            if (_on) Updated?.Invoke(s);
        }

        public void Start(int intervalMs)
        {
            lock (_hub._lock)
            {
                Interval = intervalMs;
                _on = true;
                if (!_hub._active.Contains(this)) _hub._active.Add(this);
            }
            _hub.Reevaluate();
        }

        public void Stop()
        {
            lock (_hub._lock)
            {
                _on = false;
                _hub._active.Remove(this);
            }
            _hub.Reevaluate();
        }

        public void Dispose()
        {
            Stop();
            _hub._inner.Updated -= OnInner;
        }
    }
}
