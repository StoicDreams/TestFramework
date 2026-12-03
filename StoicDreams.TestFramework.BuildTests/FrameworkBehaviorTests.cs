namespace StoicDreams.Tests;

public class FrameworkBehaviorTests : TestFramework
{
    [Fact]
    public void Verify_AddService_With_Substitute_Handler_Registers_The_Substitute()
    {
        ArrangeTest<ISampleChildA>(options =>
        {
            options.AddService<ISampleChildA>(sub =>
            {
                sub.DoSomething("input").Returns("mocked");
                return sub;
            });
        })
        .Act(a => a.Service.DoSomething("input"))
        .Assert(a => a.GetResult<string>().Should().Be("mocked"));
    }

    [Fact]
    public void Verify_ActThrowsException_Fails_On_Console_Watch_When_Nothing_Is_Thrown()
    {
        Action act = () => ArrangeUnitTest<SampleChildA>(options => options.WatchConsole("watched message"))
            .ActThrowsException(a => Console.WriteLine("watched message"));

        act.Should().Throw<ConsoleWatchException>();
    }

    [Fact]
    public void Verify_ActThrowsException_Of_Exception_Fails_On_Console_Watch_When_Nothing_Is_Thrown()
    {
        Action act = () => ArrangeUnitTest<SampleChildA>(options => options.WatchConsole("watched message"))
            .ActThrowsException<Exception>(a => Console.WriteLine("watched message"));

        act.Should().Throw<ConsoleWatchException>();
    }

    [Fact]
    public void Verify_ActThrowsException_Reports_Wrong_Exception_Type()
    {
        Action act = () => ArrangeUnitTest<SampleChildA>()
            .ActThrowsException<ArgumentException>(a => { throw new InvalidOperationException("wrong"); });

        act.Should().Throw<ActException>();
    }

    [Fact]
    public async Task Verify_Console_Watch_Only_Sees_Output_Of_Its_Own_Test()
    {
        using Barrier barrier = new(2);
        Task watcher = Task.Run(() =>
        {
            ArrangeUnitTest<SampleChildA>(options => options.WatchConsole("other test message"))
                .Act(a =>
                {
                    barrier.SignalAndWait();
                    barrier.SignalAndWait();
                });
        }, TestContext.Current.CancellationToken);
        Task writer = Task.Run(() =>
        {
            ArrangeUnitTest<SampleChildA>()
                .Act(a =>
                {
                    barrier.SignalAndWait();
                    Console.WriteLine("other test message");
                    barrier.SignalAndWait();
                });
        }, TestContext.Current.CancellationToken);

        await Task.WhenAll(watcher, writer);
    }

    [Fact]
    public void Verify_Console_Watch_Works_After_An_Expected_Exception()
    {
        IActions<SampleChildA> actions = ArrangeUnitTest<SampleChildA>(options => options.WatchConsole("watched message"))
            .ActThrowsException<InvalidOperationException>(a => { throw new InvalidOperationException("expected"); });

        Action act = () => actions.Act(a => Console.WriteLine("watched message"));

        act.Should().Throw<ConsoleWatchException>();
    }

    [Fact]
    public void Verify_Act_Keeps_Value_Of_Task_Returned_Without_Await()
    {
        ArrangeUnitTest<AsyncValueService>()
            .Act(a => a.Service.GetValueAsync())
            .Assert(a => a.GetResult<int>().Should().Be(42))
            .Act(a => a.Service.DoWorkAsync())
            .Assert(a => a.GetResult<int>().Should().Be(42));
    }

    [Fact]
    public void Verify_BeOfType_Requires_The_Exact_Type()
    {
        object value = new ArgumentNullException();

        value.Should().BeOfType<ArgumentNullException>();
        Action act = () => value.Should().BeOfType<ArgumentException>();
        act.Should().Throw<TestFailException>();
    }

    [Fact]
    public void Verify_BeEquivalentTo_Compares_Derived_Members()
    {
        Shape first = new Circle { Radius = 1 };
        Shape second = new Circle { Radius = 2 };

        first.Should().NotBeEquivalentTo(second);
        Action act = () => first.Should().BeEquivalentTo(second);
        act.Should().Throw<TestFailException>();
        first.Should().BeEquivalentTo(new Circle { Radius = 1 });
    }

    [Fact]
    public void Verify_BeEquivalentTo_Compares_Public_Fields()
    {
        FieldsOnly first = new() { Value = 1 };
        FieldsOnly second = new() { Value = 2 };

        first.Should().NotBeEquivalentTo(second);
        first.Should().BeEquivalentTo(new FieldsOnly { Value = 1 });
    }

    [Fact]
    public void Verify_Dispose_Disposes_Services_Of_ArrangeTest()
    {
        DisposableService service;
        using (IActions<DisposableService> actions = ArrangeTest<DisposableService>(options => options.AddService<DisposableService>()))
        {
            service = actions.ToResult();
            service.IsDisposed.Should().BeFalse();
        }
        service.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public void Verify_Dispose_Disposes_Services_Of_ArrangeIntegrationTest()
    {
        DisposableService service;
        using (IActions<DisposableService> actions = ArrangeIntegrationTest<DisposableService>(null, services => services.AddScoped<DisposableService>()))
        {
            service = actions.ToResult();
        }
        service.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public void Verify_Dispose_Disposes_Services_Of_ArrangeUnitTest()
    {
        DisposableService service;
        using (IActions<DisposableService> actions = ArrangeUnitTest<DisposableService>())
        {
            service = actions.ToResult();
        }
        service.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public void Verify_Disposing_Test_Class_Disposes_Arranged_Services()
    {
        DisposableService service;
        using (DisposalHarness harness = new())
        {
            service = harness.ArrangeDisposable().ToResult();
            service.IsDisposed.Should().BeFalse();
        }
        service.IsDisposed.Should().BeTrue();
    }

    private sealed class DisposalHarness : TestFramework
    {
        internal IActions<DisposableService> ArrangeDisposable() => ArrangeUnitTest<DisposableService>();
    }

    public class DisposableService : IDisposable
    {
        public bool IsDisposed { get; private set; }
        public void Dispose() => IsDisposed = true;
    }

    public class AsyncValueService
    {
        public Task<int> GetValueAsync() => Task.FromResult(42);
        public async Task DoWorkAsync() => await Task.Yield();
    }

    public abstract class Shape { }

    public class Circle : Shape
    {
        public int Radius { get; set; }
    }

    public class FieldsOnly
    {
        public int Value;
    }
}

internal static class DisposableServiceActionsExtensions
{
    internal static FrameworkBehaviorTests.DisposableService ToResult(this IActions<FrameworkBehaviorTests.DisposableService> actions)
    {
        FrameworkBehaviorTests.DisposableService? service = null;
        actions.Assert(a => { service = a.Service; });
        return service!;
    }
}
