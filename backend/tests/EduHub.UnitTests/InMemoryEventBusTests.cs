using EduHub.Shared.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace EduHub.UnitTests;

public class InMemoryEventBusTests
{
    public record TestEvent(string Value);

    private class RecordingHandler(List<string> log, string name) : IEventHandler<TestEvent>
    {
        public Task HandleAsync(TestEvent @event, CancellationToken cancellationToken = default)
        {
            log.Add($"{name}:{@event.Value}");
            return Task.CompletedTask;
        }
    }

    private class ThrowingHandler : IEventHandler<TestEvent>
    {
        public Task HandleAsync(TestEvent @event, CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("Simulated handler failure");
        }
    }

    [Fact]
    public async Task PublishAsync_ShouldInvokeAllRegisteredHandlers()
    {
        var calls = new List<string>();
        var services = new ServiceCollection();
        services.AddScoped<IEventHandler<TestEvent>>(_ => new RecordingHandler(calls, "H1"));
        services.AddScoped<IEventHandler<TestEvent>>(_ => new RecordingHandler(calls, "H2"));
        var provider = services.BuildServiceProvider();

        var bus = new InMemoryEventBus(provider, Mock.Of<ILogger<InMemoryEventBus>>());
        await bus.PublishAsync(new TestEvent("ok"));

        Assert.Equal(["H1:ok", "H2:ok"], calls);
    }

    [Fact]
    public async Task PublishAsync_WhenOneHandlerFails_ShouldLogAndNotBreakOtherHandlers()
    {
        var calls = new List<string>();
        var services = new ServiceCollection();
        services.AddScoped<IEventHandler<TestEvent>>(_ => new ThrowingHandler());
        services.AddScoped<IEventHandler<TestEvent>>(_ => new RecordingHandler(calls, "Survivor"));
        var provider = services.BuildServiceProvider();

        var logger = new Mock<ILogger<InMemoryEventBus>>();
        var bus = new InMemoryEventBus(provider, logger.Object);

        await bus.PublishAsync(new TestEvent("resilient"));

        Assert.Equal(["Survivor:resilient"], calls);
        logger.Verify(
            l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<InvalidOperationException>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }
}

