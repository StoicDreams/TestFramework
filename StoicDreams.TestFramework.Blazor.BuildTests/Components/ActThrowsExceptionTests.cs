namespace StoicDreams.Tests;

public class ActThrowsExceptionTests : TestFrameworkBlazor
{
    [Fact]
    public void Verify_Wrong_Exception_Type_Is_Reported()
    {
        IRenderActions<World> actions = ArrangeRenderTest<World>(options => { }, services =>
        {
            services.AddSub<ICache>();
            return services;
        });

        ActException exception = Assert.Throws<ActException>(() =>
            actions.ActThrowsException<ArgumentException>(a => { throw new InvalidOperationException("wrong type"); }));

        Assert.Contains(nameof(InvalidOperationException), exception.Message);
        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Fact]
    public void Verify_Console_Watch_Fails_When_Nothing_Is_Thrown()
    {
        IRenderActions<World> actions = ArrangeRenderTest<World>(options => options.WatchConsole("watched message"), services =>
        {
            services.AddSub<ICache>();
            return services;
        });

        Assert.Throws<ConsoleWatchException>(() =>
            actions.ActThrowsException(a => Console.WriteLine("watched message")));
    }

    [Fact]
    public void Verify_Dispose_Disposes_Rendered_Component()
    {
        bool renderIsDisposed = false;
        using (IRenderActions<HelloWorld> actions = ArrangeRenderTest<HelloWorld>(options =>
        {
            options.AddStub<Hello>("MockedHello");
            options.AddStub<World>("MockedWorld");
            options.Parameters.Add("OnDispose", () => { renderIsDisposed = true; });
        }, services =>
        {
            services.AddSub<ICache>();
            return services;
        }))
        {
            renderIsDisposed.Should().BeFalse();
        }
        renderIsDisposed.Should().BeTrue();
    }

    [Fact]
    public void Verify_Disposing_Test_Class_Disposes_Rendered_Component()
    {
        bool renderIsDisposed = false;
        using (DisposalHarness harness = new())
        {
            harness.Arrange(() => { renderIsDisposed = true; });
            renderIsDisposed.Should().BeFalse();
        }
        renderIsDisposed.Should().BeTrue();
    }

    private sealed class DisposalHarness : TestFrameworkBlazor
    {
        internal IRenderActions<HelloWorld> Arrange(Action onDispose) => ArrangeRenderTest<HelloWorld>(options =>
        {
            options.AddStub<Hello>("MockedHello");
            options.AddStub<World>("MockedWorld");
            options.Parameters.Add("OnDispose", onDispose);
        }, services =>
        {
            services.AddSub<ICache>();
            return services;
        });
    }
}
