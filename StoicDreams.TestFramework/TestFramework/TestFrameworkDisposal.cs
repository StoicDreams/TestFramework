namespace StoicDreams;

/// <summary>
/// Disposes everything the Arrange methods created for a test (service providers, scopes, bUnit contexts)
/// when the test runner disposes the test class instance, which xUnit and MSTest do after each test.
/// </summary>
public abstract partial class TestFramework : IDisposable
{
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Override to dispose resources of a derived test class; call base.Dispose(disposing) to keep the automatic disposal.
    /// </summary>
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing) return;
        IDisposable[] tracked;
        lock (TrackedDisposables)
        {
            tracked = [.. TrackedDisposables];
            TrackedDisposables.Clear();
        }
        List<Exception> errors = [];
        for (int index = tracked.Length - 1; index >= 0; index--)
        {
            try
            {
                tracked[index].Dispose();
            }
            catch (Exception ex)
            {
                errors.Add(ex);
            }
        }
        if (errors.Count == 1) throw errors[0];
        if (errors.Count > 1) throw new AggregateException("Disposing test resources failed.", errors);
    }

    /// <summary>
    /// Dispose the given object when this test class instance is disposed.
    /// </summary>
    protected T TrackForDisposal<T>(T disposable)
        where T : IDisposable
    {
        lock (TrackedDisposables)
        {
            TrackedDisposables.Add(disposable);
        }
        return disposable;
    }

    private List<IDisposable> TrackedDisposables { get; } = [];
}
