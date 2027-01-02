using STDesk.Server.Security;

namespace STDesk.Server.Tests;

public sealed class PairingSessionTests
{
    private readonly ManualTimeProvider _time = new();
    private readonly PairingSession _session;

    public PairingSessionTests()
    {
        _session = new PairingSession(_time);
    }

    [Fact]
    public void TryConsume_WithoutStart_Fails()
    {
        Assert.False(_session.IsActive);
        Assert.False(_session.TryConsume("cualquier-cosa"));
    }

    [Fact]
    public void TryConsume_CurrentCode_SucceedsOnlyOnce()
    {
        string code = _session.Start();

        Assert.True(_session.TryConsume(code));
        Assert.True(_session.Consumed.IsCompleted);
        Assert.False(_session.TryConsume(code));
        Assert.False(_session.IsActive);
    }

    [Fact]
    public void TryConsume_WrongCode_FailsAndKeepsTheCodeValid()
    {
        string code = _session.Start();

        Assert.False(_session.TryConsume("codigo-falso"));
        Assert.False(_session.TryConsume(code + "x"));
        Assert.True(_session.TryConsume(code));
    }

    [Fact]
    public void TryConsume_AfterLifetime_Fails()
    {
        string code = _session.Start();

        _time.Advance(PairingSession.Lifetime);

        Assert.False(_session.IsActive);
        Assert.False(_session.TryConsume(code));
    }

    [Fact]
    public void Start_InvalidatesThePreviousCode()
    {
        string first = _session.Start();
        string second = _session.Start();

        Assert.NotEqual(first, second);
        Assert.False(_session.TryConsume(first));
        Assert.True(_session.TryConsume(second));
    }

    [Fact]
    public void Stop_InvalidatesTheCode()
    {
        string code = _session.Start();

        _session.Stop();

        Assert.False(_session.TryConsume(code));
    }

    [Fact]
    public void Start_SetsExpiresAtToLifetimeFromNow()
    {
        _session.Start();

        Assert.Equal(_time.GetUtcNow() + PairingSession.Lifetime, _session.ExpiresAt);
    }

    [Fact]
    public async Task ReportPaired_CompletesWithTheDeviceName_AndStartResetsIt()
    {
        _session.TryConsume(_session.Start());
        _session.ReportPaired("Pixel 8");

        Assert.Equal("Pixel 8", await _session.Paired);

        _session.Start();

        Assert.False(_session.Paired.IsCompleted);
    }

    [Fact]
    public void Start_AfterConsumed_GivesAFreshConsumedTask()
    {
        _session.TryConsume(_session.Start());

        _session.Start();

        Assert.False(_session.Consumed.IsCompleted);
    }
}
