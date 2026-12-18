using HandDeck.Core.Dashboard;

namespace HandDeck.Server;

public sealed record LayoutRequest(string Id, string Action, LayoutFile? File);
public sealed record LayoutReply(string Id, string Status, LayoutFile? File = null);

/// <summary>One desktop-initiated, short-lived exchange per paired device.</summary>
public sealed class LayoutExchange
{
    private sealed record Pending(LayoutRequest Request, TaskCompletionSource<LayoutReply> Completion);
    private readonly Dictionary<string, Pending> _pending = [];
    private readonly object _gate = new();

    public async Task<LayoutReply> StartAsync(string deviceId, string action, LayoutFile? file,
        CancellationToken cancellation = default)
    {
        if (action == "pull" ? file != null : action is not ("add" or "replace") || file?.Valid() != true)
            throw new ArgumentException("Invalid transfer");
        var request = new LayoutRequest(Guid.NewGuid().ToString("N"), action, file);
        var pending = new Pending(request, new(TaskCreationOptions.RunContinuationsAsynchronously));
        lock (_gate)
            if (!_pending.TryAdd(deviceId, pending)) throw new InvalidOperationException("Busy");
        try { return await pending.Completion.Task.WaitAsync(TimeSpan.FromMinutes(2), cancellation); }
        finally
        {
            lock (_gate)
                if (_pending.GetValueOrDefault(deviceId) == pending) _pending.Remove(deviceId);
        }
    }

    public LayoutRequest? Peek(string deviceId)
    {
        lock (_gate) return _pending.GetValueOrDefault(deviceId)?.Request;
    }

    public void Disconnect(string deviceId)
    {
        lock (_gate)
            if (_pending.Remove(deviceId, out var item)) item.Completion.TrySetCanceled();
    }

    public bool Complete(string deviceId, LayoutReply reply)
    {
        lock (_gate)
        {
            if (!_pending.TryGetValue(deviceId, out var item) || item.Request.Id != reply.Id ||
                reply.Status is not ("ok" or "declined" or "error")) return false;
            if (item.Request.Action == "pull" && reply.Status == "ok" ? reply.File?.Valid() != true : reply.File != null)
                return false;
            _pending.Remove(deviceId);
            return item.Completion.TrySetResult(reply);
        }
    }
}
