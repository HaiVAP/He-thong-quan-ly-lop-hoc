using EduHub.Shared.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace EduHub.Tests;

public class EventBusTests
{
    [Fact]
    public async Task Publishes_to_all_handlers_and_continues_after_handler_error()
    {
        var secondHandler = new RecordingHandler();
        var services = new ServiceCollection();
        services.AddSingleton<IEventHandler<TestEvent>>(new ThrowingHandler());
        services.AddSingleton<IEventHandler<TestEvent>>(secondHandler);
        using var provider = services.BuildServiceProvider();

        var bus = new InMemoryEventBus(provider, NullLogger<InMemoryEventBus>.Instance);
        await bus.PublishAsync(new TestEvent("test"));

        Assert.True(secondHandler.Called);
        Assert.Equal("test", secondHandler.Received);
    }

    [Fact]
    public async Task Publishes_only_to_handlers_of_the_event_type()
    {
        var matching = new RecordingHandler();
        var other = new OtherHandler();
        var services = new ServiceCollection();
        services.AddSingleton<IEventHandler<TestEvent>>(matching);
        services.AddSingleton<IEventHandler<OtherEvent>>(other);
        using var provider = services.BuildServiceProvider();

        var bus = new InMemoryEventBus(provider, NullLogger<InMemoryEventBus>.Instance);
        await bus.PublishAsync(new TestEvent("only-this"));

        Assert.True(matching.Called);
        Assert.Equal("only-this", matching.Received);
        Assert.False(other.Called);
    }

    private sealed record TestEvent(string Value);

    private sealed class ThrowingHandler : IEventHandler<TestEvent>
    {
        public Task HandleAsync(TestEvent @event, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("handler failed");
    }

    private sealed class RecordingHandler : IEventHandler<TestEvent>
    {
        public bool Called { get; private set; }
        public string? Received { get; private set; }

        public Task HandleAsync(TestEvent @event, CancellationToken cancellationToken = default)
        {
            Called = true;
            Received = @event.Value;
            return Task.CompletedTask;
        }
    }

    private sealed record OtherEvent(string Value);

    private sealed class OtherHandler : IEventHandler<OtherEvent>
    {
        public bool Called { get; private set; }

        public Task HandleAsync(OtherEvent @event, CancellationToken cancellationToken = default)
        {
            Called = true;
            return Task.CompletedTask;
        }
    }
}
