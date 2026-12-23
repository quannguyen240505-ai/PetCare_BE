using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using PetCare.API.Exceptions;
using PetCare.API.Services.Implementations;
using Xunit;

namespace PetCare.UnitTests;

public sealed class AccountEmailSenderTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("0")]
    [InlineData("61")]
    [InlineData("abc")]
    public void InvalidTimeoutReportsAccountEmailUnavailable(string timeout)
    {
        var error = Assert.Throws<AccountEmailException>(() => Sender(587, timeout).EnsureAvailable());
        Assert.Equal("ACCOUNT_EMAIL_UNAVAILABLE", error.ErrorCode);
    }

    [Fact]
    public async Task StalledConnectionReturnsTimeout()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var sender = Sender(((IPEndPoint)listener.LocalEndpoint).Port, "1");
        var send = sender.SendVerificationAsync("test@example.test", "012345", Ct);
        using var connection = await listener.AcceptTcpClientAsync(Ct);

        var error = await Assert.ThrowsAsync<AccountEmailException>(() => send.WaitAsync(TimeSpan.FromSeconds(5), Ct));
        Assert.Equal("ACCOUNT_EMAIL_TIMEOUT", error.ErrorCode);
    }

    [Fact]
    public async Task RequestCancellationRemainsCancellation()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        var sender = Sender(((IPEndPoint)listener.LocalEndpoint).Port, "30");
        var send = sender.SendPasswordResetAsync("test@example.test", "012345", canceled.Token);
        using var connection = await listener.AcceptTcpClientAsync(Ct);
        await canceled.CancelAsync();

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => send.WaitAsync(TimeSpan.FromSeconds(5), Ct));
        Assert.Equal(canceled.Token, error.CancellationToken);
    }

    private static SmtpAccountEmailSender Sender(int port, string timeout)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AccountEmail:Host"] = "127.0.0.1",
            ["AccountEmail:Port"] = port.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["AccountEmail:From"] = "sender@example.test",
            ["AccountEmail:TimeoutSeconds"] = timeout
        }).Build();
        return new SmtpAccountEmailSender(configuration, NullLogger<SmtpAccountEmailSender>.Instance);
    }
}
