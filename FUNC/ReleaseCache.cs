namespace FUNC
{
    // The latest version of one GitHub release, shared by the tray, the dashboard and the
    // node auto-updater. GitHub allows 60 unauthenticated requests an hour per IP, shared
    // across every lookup, so answers are kept for Ttl; a forced refresh (the dashboard's
    // Settings opening) still reuses one younger than RefreshFloor.
    public sealed class ReleaseCache(Func<Task<string>> fetch)
    {
        private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(30);
        private static readonly TimeSpan RefreshFloor = TimeSpan.FromMinutes(1);

        private readonly SemaphoreSlim gate = new(1, 1);
        private (DateTimeOffset At, string? Value) entry;

        // The cached version, looked up again once stale; null until GitHub has answered
        // once. A failed lookup keeps the last good value and is retried on the next call.
        public async Task<string?> Get(bool refresh = false)
        {
            await gate.WaitAsync();
            try
            {
                if (entry.Value != null && DateTimeOffset.UtcNow - entry.At < (refresh ? RefreshFloor : Ttl))
                    return entry.Value;
                try { return await FetchLocked(); }
                catch { return entry.Value; }
            }
            finally
            {
                gate.Release();
            }
        }

        // Asks GitHub now and caches the answer, throwing on failure for callers that report it.
        public async Task<string> Fetch()
        {
            await gate.WaitAsync();
            try { return await FetchLocked(); }
            finally { gate.Release(); }
        }

        private async Task<string> FetchLocked()
        {
            string value = await fetch();
            entry = (DateTimeOffset.UtcNow, value);
            return value;
        }
    }
}
