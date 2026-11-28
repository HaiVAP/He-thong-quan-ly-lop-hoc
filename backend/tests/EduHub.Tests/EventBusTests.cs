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

        public Task HandleAsync(TestEvent @event, CancellationToken cancellationToken = default)
        {
            Called = true;
            return Task.CompletedTask;
        }
    }
}
