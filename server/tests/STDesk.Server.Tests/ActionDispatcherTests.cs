using Microsoft.Extensions.Logging.Abstractions;
using STDesk.Core.Integrations;
using STDesk.Server.Actions;

namespace STDesk.Server.Tests;

public sealed class ActionDispatcherTests
{
    [Fact]
    public async Task DispatchAsync_ExecutesActionByFullId()
    {
        bool executed = false;
        var integration = new FakeIntegration("media", IntegrationAction.Create("next", "Next", _ =>
        {
            executed = true;
            return Task.CompletedTask;
        }));
        ActionDispatcher dispatcher = CreateDispatcher(integration);

        DispatchResult result = await dispatcher.DispatchAsync("media.next", null, CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.True(executed);
    }

    [Fact]
    public async Task DispatchAsync_UnknownAction_ReturnsFailure()
    {
        ActionDispatcher dispatcher = CreateDispatcher(new FakeIntegration("media"));

        DispatchResult result = await dispatcher.DispatchAsync("media.doesNotExist", null, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("media.doesNotExist", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DispatchAsync_IntegrationActionException_ReturnsItsMessage()
    {
        var integration = new FakeIntegration("todo", IntegrationAction.Create("complete", "Complete",
            _ => throw new IntegrationActionException("Task not found")));
        ActionDispatcher dispatcher = CreateDispatcher(integration);

        DispatchResult result = await dispatcher.DispatchAsync("todo.complete", null, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("Task not found", result.Error);
    }

    [Fact]
    public async Task DispatchAsync_UnexpectedException_DoesNotLeakDetails()
    {
        var integration = new FakeIntegration("todo", IntegrationAction.Create("complete", "Complete",
            _ => throw new InvalidOperationException(@"C:\secret\path.txt")));
        ActionDispatcher dispatcher = CreateDispatcher(integration);

        DispatchResult result = await dispatcher.DispatchAsync("todo.complete", null, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.DoesNotContain("secret", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_DuplicateActionIds_Throws()
    {
        IntegrationAction action = IntegrationAction.Create("next", "Next", _ => Task.CompletedTask);

        Assert.Throws<InvalidOperationException>(() =>
            CreateDispatcher(new FakeIntegration("media", action), new FakeIntegration("media", action)));
    }

    private static ActionDispatcher CreateDispatcher(params IIntegration[] integrations) =>
        new(integrations, NullLogger<ActionDispatcher>.Instance);
}
