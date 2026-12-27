using KeyLayout.Windows;

namespace KeyLayoutStudio;

internal sealed class TrialRequests
{
    private int pending;
    internal bool Busy => pending != 0;

    internal async Task<RuntimeStatus?> RunAsync(Func<Task<RuntimeStatus>> submit, Action refresh, bool urgent = false)
    {
        if (Busy && !urgent) return null;
        pending++;
        try
        {
            refresh();
            return await submit();
        }
        finally
        {
            pending--;
            refresh();
        }
    }
}
