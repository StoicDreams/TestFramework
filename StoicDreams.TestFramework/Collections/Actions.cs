namespace StoicDreams;

public class Actions : IActions
{
    public Actions(object input)
    {
        Value = input;
    }

    public IActions Act<T>(Func<T, object> action)
    {
        ConsoleHelper.WatchConsole(() =>
        {
            Result = action((T)Value);
        });
        return this;
    }

    public IActions Act<T>(Func<T, Task<object>> action)
    {
        ConsoleHelper.WatchConsole(() =>
        {
            Result = action((T)Value).GetAwaiter().GetResult();
        });
        return this;
    }

    public IActions ActThrowsException(Action action)
    {
        Result = ActionsHelper.ExpectException<Exception>(ConsoleHelper, action);
        return this;
    }

    public IActions ActThrowsException(Func<Task> action)
    {
        Result = ActionsHelper.ExpectException<Exception>(ConsoleHelper, () => action.Invoke().GetAwaiter().GetResult());
        return this;
    }

    public IActions ActThrowsException<TException>(Action action)
        where TException : Exception
    {
        Result = ActionsHelper.ExpectException<TException>(ConsoleHelper, action);
        return this;
    }

    public IActions ActThrowsException<TException>(Func<Task> action)
        where TException : Exception
    {
        Result = ActionsHelper.ExpectException<TException>(ConsoleHelper, () => action.Invoke().GetAwaiter().GetResult());
        return this;
    }

    public IActions Assert<T>(Action<T?> action)
    {
        ConsoleHelper.WatchConsole(() =>
        {
            action((T?)Result);
        });
        return this;
    }

    internal void SetConsoleWatch(string[] consoleWatch)
    {
        ConsoleHelper.ConsoleWatch = consoleWatch;
    }

    private ConsoleHelper ConsoleHelper { get; } = new();
    private object Value { get; }
    private object? Result { get; set; }
}

public class Actions<TInstance> : IActions<TInstance>
    where TInstance : class
{
    internal Actions(IServiceProvider serviceProvider, TInstance service)
    {
        ServiceProvider = serviceProvider;
        Service = service;
        Arrangement = new Arrangement<TInstance>(serviceProvider, service);
    }

    public IActions<TInstance> Act(Action<IArrangement<TInstance>> action)
    {
        ConsoleHelper.WatchConsole(() =>
        {
            action?.Invoke(Arrangement);
        });
        return this;
    }

    public IActions<TInstance> Act(Func<IArrangement<TInstance>, object?> action)
    {
        ConsoleHelper.WatchConsole(() =>
        {
            Arrangement.Result = action?.Invoke(Arrangement);
        });
        return this;
    }

    /// <summary>
    /// Also chosen by C# for a lambda that returns a Task&lt;T&gt; without async/await, so the task's value, when it has one, becomes the result.
    /// </summary>
    public IActions<TInstance> Act(Func<IArrangement<TInstance>, Task> action)
    {
        ConsoleHelper.WatchConsole(() =>
        {
            if (action?.Invoke(Arrangement) is not Task task) return;
            task.GetAwaiter().GetResult();
            if (ActionsHelper.TryGetTaskResult(task, out object? result))
            {
                Arrangement.Result = result;
            }
        });
        return this;
    }

    public IActions<TInstance> Act(Func<IArrangement<TInstance>, Task<object?>> action)
    {
        ConsoleHelper.WatchConsole(() =>
        {
            Arrangement.Result = action?.Invoke(Arrangement).GetAwaiter().GetResult();
        });
        return this;
    }

    public IActions<TInstance> ActThrowsException(Action<IArrangement<TInstance>> action)
    {
        Arrangement.Result = ActionsHelper.ExpectException<Exception>(ConsoleHelper, () => action.Invoke(Arrangement));
        return this;
    }

    public IActions<TInstance> ActThrowsException(Func<IArrangement<TInstance>, Task> action)
    {
        Arrangement.Result = ActionsHelper.ExpectException<Exception>(ConsoleHelper, () => action.Invoke(Arrangement).GetAwaiter().GetResult());
        return this;
    }

    public IActions<TInstance> ActThrowsException<TException>(Action<IArrangement<TInstance>> action)
        where TException : Exception
    {
        Arrangement.Result = ActionsHelper.ExpectException<TException>(ConsoleHelper, () => action.Invoke(Arrangement));
        return this;
    }

    public IActions<TInstance> ActThrowsException<TException>(Func<IArrangement<TInstance>, Task> action)
        where TException : Exception
    {
        Arrangement.Result = ActionsHelper.ExpectException<TException>(ConsoleHelper, () => action.Invoke(Arrangement).GetAwaiter().GetResult());
        return this;
    }

    public IActions<TInstance> Assert(Action<IArrangement<TInstance>> action)
    {
        ConsoleHelper.WatchConsole(() =>
        {
            action?.Invoke(Arrangement);
        });
        return this;
    }

    public IActions<TInstance> Assert(Func<IArrangement<TInstance>, Task> action)
    {
        ConsoleHelper.WatchConsole(() =>
        {
            action?.Invoke(Arrangement).GetAwaiter().GetResult();
        });
        return this;
    }

    internal void SetConsoleWatch(string[] consoleWatch)
    {
        ConsoleHelper.ConsoleWatch = consoleWatch;
    }

    /// <summary>
    /// Dispose the service provider and scope created for this test, which disposes the services they created.
    /// </summary>
    public void Dispose()
    {
        for (int index = Owned.Count - 1; index >= 0; index--)
        {
            switch (Owned[index])
            {
                case IAsyncDisposable asyncDisposable:
                    asyncDisposable.DisposeAsync().AsTask().GetAwaiter().GetResult();
                    break;
                case IDisposable disposable:
                    disposable.Dispose();
                    break;
            }
        }
        Owned.Clear();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Take ownership of an object to dispose with this instance. Objects are disposed in reverse order.
    /// </summary>
    internal Actions<TInstance> Own(object owned)
    {
        Owned.Add(owned);
        return this;
    }

    private List<object> Owned { get; } = [];
    private ConsoleHelper ConsoleHelper { get; } = new();
    private Arrangement<TInstance> Arrangement { get; }
    private TInstance Service { get; }
    private IServiceProvider ServiceProvider { get; }
}

internal static class ActionsHelper
{
    /// <summary>
    /// Run the action expecting it to throw TException, and return that exception.
    /// Throws <see cref="ActException"/> when nothing or another exception type is thrown,
    /// and <see cref="ConsoleWatchException"/> when nothing is thrown but the console contained a watched message.
    /// </summary>
    internal static TException ExpectException<TException>(ConsoleHelper consoleHelper, Action action)
        where TException : Exception
    {
        Exception? exception = consoleHelper.CatchException(action);
        return exception switch
        {
            TException expected => expected,
            null => throw new ActException(typeof(TException) == typeof(Exception)
                ? "Exception was expected but no exception was thrown"
                : $"Exception of type {typeof(TException).FullName} was expected but no exception was thrown"),
            _ => throw new ActException($"Exception of type {typeof(TException).FullName} was expected but {exception.GetType().FullName} was thrown instead.", exception),
        };
    }

    /// <summary>
    /// Get the value of a completed Task&lt;T&gt;. Returns false for a Task without a value,
    /// including the Task&lt;VoidTaskResult&gt; the runtime uses for async methods that return Task.
    /// </summary>
    internal static bool TryGetTaskResult(Task task, out object? result)
    {
        result = null;
        for (Type? type = task.GetType(); type is not null && type != typeof(Task); type = type.BaseType)
        {
            if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(Task<>)) continue;
            if (type.GetGenericArguments()[0].FullName == "System.Threading.Tasks.VoidTaskResult") return false;
            result = type.GetProperty(nameof(Task<object>.Result))!.GetValue(task);
            return true;
        }
        return false;
    }
}
