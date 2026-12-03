namespace StoicDreams;

public class RenderActions<TComponent> : IRenderActions<TComponent>
    where TComponent : IComponent
{
    internal RenderActions(BunitContext context, IRenderedComponent<TComponent> render)
    {
        Context = context;
        Arrangement = new RenderArrangement<TComponent>(context, render);
    }

    public IRenderActions<TComponent> Act(Action<IRenderArrangement<TComponent>>? action = null)
    {
        Arrangement.Result = null;
        try
        {
            ConsoleHelper.WatchConsole(() =>
            {
                action?.Invoke(Arrangement);
                if (Arrangement.Render.IsDisposed)
                {
                    Arrangement.Result = "The component has been removed from the render tree";
                }
                else
                {
                    Arrangement.Result = Arrangement.Render.Markup;
                }
            });
        }
        catch (Exception ex)
        {
            throw new ActException(Arrangement.BuildExceptionMessage(ex.Message));
        }
        return this;
    }

    public IRenderActions<TComponent> Act(Func<IRenderArrangement<TComponent>, Task>? action = null)
    {
        try
        {
            ConsoleHelper.WatchConsole(() =>
            {
                Arrangement.Result = null;
                action?.Invoke(Arrangement).GetAwaiter().GetResult();
                Arrangement.Result = Arrangement.Render.Markup;
            });
        }
        catch (Exception ex)
        {
            throw new ActException(Arrangement.BuildExceptionMessage(ex.Message));
        }
        return this;
    }

    public IRenderActions<TComponent> ActThrowsException(Action<IRenderArrangement<TComponent>>? action = null)
    {
        Arrangement.Result = null;
        Exception? ex = ConsoleHelper.CatchException(() => action?.Invoke(Arrangement));
        if (ex is null)
        {
            throw new ActException(Arrangement.BuildExceptionMessage("Expected exception was not thrown."));
        }
        Arrangement.Result = ex.Message;
        return this;
    }

    public IRenderActions<TComponent> ActThrowsException(Func<IRenderArrangement<TComponent>, Task>? action = null)
    {
        Arrangement.Result = null;
        Exception? ex = ConsoleHelper.CatchException(() => action?.Invoke(Arrangement).GetAwaiter().GetResult());
        if (ex is null)
        {
            throw new ActException(Arrangement.BuildExceptionMessage("Expected exception was not thrown."));
        }
        Arrangement.Result = ex.Message;
        return this;
    }

    public IRenderActions<TComponent> ActThrowsException<TException>(Action<IRenderArrangement<TComponent>>? action = null)
        where TException : Exception
    {
        Arrangement.Result = null;
        Exception? ex = ConsoleHelper.CatchException(() => action?.Invoke(Arrangement));
        return ExpectException<TException>(ex);
    }

    public IRenderActions<TComponent> ActThrowsException<TException>(Func<IRenderArrangement<TComponent>, Task>? action = null)
        where TException : Exception
    {
        Arrangement.Result = null;
        Exception? ex = ConsoleHelper.CatchException(() => action?.Invoke(Arrangement).GetAwaiter().GetResult());
        return ExpectException<TException>(ex);
    }

    private IRenderActions<TComponent> ExpectException<TException>(Exception? ex)
        where TException : Exception
    {
        if (ex is TException expected)
        {
            Arrangement.Result = expected.Message;
            return this;
        }
        if (ex is null)
        {
            throw new ActException(Arrangement.BuildExceptionMessage($"Expected exception of type {typeof(TException).Name} was not thrown."));
        }
        throw new ActException(Arrangement.BuildExceptionMessage($"Expected exception of type {typeof(TException).Name} but {ex.GetType().Name} was thrown: {ex.Message}"), ex);
    }

    public IRenderActions<TComponent> Act(Func<IRenderArrangement<TComponent>, object?> action)
    {
        try
        {
            ConsoleHelper.WatchConsole(() =>
            {
                Arrangement.Result = action?.Invoke(Arrangement);
            });
        }
        catch (Exception ex)
        {
            throw new ActException(Arrangement.BuildExceptionMessage(ex.Message));
        }
        return this;
    }

    public IRenderActions<TComponent> Act(Func<IRenderArrangement<TComponent>, Task<object?>> action)
    {
        try
        {
            ConsoleHelper.WatchConsole(() =>
            {
                Arrangement.Result = action?.Invoke(Arrangement).GetAwaiter().GetResult();
            });
        }
        catch (Exception ex)
        {
            throw new ActException(Arrangement.BuildExceptionMessage(ex.Message));
        }
        return this;
    }

    public IRenderActions<TComponent> Assert(Action<IRenderArrangement<TComponent>> action)
    {
        try
        {
            ConsoleHelper.WatchConsole(() =>
            {
                action.Invoke(Arrangement);
            });
        }
        catch (Exception ex)
        {
            throw new AssertException(Arrangement.BuildExceptionMessage(ex.Message));
        }
        return this;
    }

    public IRenderActions<TComponent> Assert(Func<IRenderArrangement<TComponent>, Task> action)
    {
        try
        {
            ConsoleHelper.WatchConsole(() =>
            {
                action.Invoke(Arrangement).GetAwaiter().GetResult();
            });
        }
        catch (Exception ex)
        {
            throw new AssertException(Arrangement.BuildExceptionMessage(ex.Message));
        }
        return this;
    }

    internal void SetConsoleWatch(string[] consoleWatch)
    {
        ConsoleHelper.ConsoleWatch = consoleWatch;
    }

    /// <summary>
    /// Dispose the bUnit context created for this test, which disposes its rendered components and services.
    /// </summary>
    public void Dispose()
    {
        if (IsDisposed) return;
        IsDisposed = true;
        Context.DisposeAsync().AsTask().GetAwaiter().GetResult();
        GC.SuppressFinalize(this);
    }

    private bool IsDisposed { get; set; }
    private BunitContext Context { get; }
    private ConsoleHelper ConsoleHelper { get; } = new();
    private RenderArrangement<TComponent> Arrangement { get; }
}
