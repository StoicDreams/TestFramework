namespace StoicDreams;

public abstract partial class TestFramework
{
    public IActions<TService> ArrangeTest<TService>(Func<IArrangeTestOptions, TService> setupHandler)
        where TService : class
    {
        IServiceCollection services = new ServiceCollection();
        return ArrangeTest(services, setupHandler);
    }

    public IActions<TService> ArrangeTest<TService>(IServiceCollection services, Func<IArrangeTestOptions, TService> setupHandler)
        where TService : class
    {
        ArrangeTestOptions options = new(services);
        TService service = setupHandler(options);
        services.AddSingleton(service);
        ServiceProvider rootProvider = services.BuildServiceProvider();
        IServiceScope scope = rootProvider.CreateScope();
        IServiceProvider serviceProvider = scope.ServiceProvider;
        Actions<TService> actions = new Actions<TService>(serviceProvider, service).Own(rootProvider).Own(scope);
        actions.SetConsoleWatch(options.ConsoleWatch);
        return TrackForDisposal(actions);
    }

    public IActions<TService> ArrangeTest<TService>(Action<IArrangeTestOptions> setupHandler)
        where TService : class
    {
        IServiceCollection services = new ServiceCollection();
        return ArrangeTest<TService>(services, setupHandler);
    }

    public IActions<TService> ArrangeTest<TService>(IServiceCollection services, Action<IArrangeTestOptions> setupHandler)
        where TService : class
    {
        ArrangeTestOptions options = new(services);
        setupHandler(options);
        ServiceProvider rootProvider = services.BuildServiceProvider();
        IServiceScope scope = rootProvider.CreateScope();
        IServiceProvider serviceProvider = scope.ServiceProvider;
        TService service = serviceProvider.GetServiceThrows<TService>();
        Actions<TService> actions = new Actions<TService>(serviceProvider, service).Own(rootProvider).Own(scope);
        actions.SetConsoleWatch(options.ConsoleWatch);
        return TrackForDisposal(actions);
    }
}
