using System.Threading.Channels;
using PetCare.API.Exceptions;
using PetCare.API.Services.Interfaces;

namespace PetCare.API.Services.Implementations;

public sealed class PasswordResetQueue(
    IServiceScopeFactory scopes, IAccountEmailSender emailSender, ILogger<PasswordResetQueue> logger) : BackgroundService
{
    private const int Capacity = 128;
    private static readonly TimeSpan MaxQueueAge = TimeSpan.FromMinutes(2);
    private readonly Lock _gate = new();
    private int _waiting;
    private readonly HashSet<string> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly Channel<(string Email, DateTime QueuedAt)> _requests =
        Channel.CreateBounded<(string, DateTime)>(new BoundedChannelOptions(Capacity)
        {
            SingleReader = true,
            FullMode = BoundedChannelFullMode.Wait
        });

    public void Request(string email)
    {
        emailSender.EnsureAvailable();
        email = email.Trim().ToLowerInvariant();
        lock (_gate)
        {
            if (_waiting == Capacity)
                throw new AccountEmailException("Account email is temporarily busy.", "ACCOUNT_EMAIL_UNAVAILABLE");
            if (_pending.Contains(email)) return;

            if (!_requests.Writer.TryWrite((email, DateTime.UtcNow)))
                throw new AccountEmailException("Account email is temporarily busy.", "ACCOUNT_EMAIL_UNAVAILABLE");

            _pending.Add(email);
            _waiting++;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var request in _requests.Reader.ReadAllAsync(stoppingToken))
        {
            lock (_gate) _waiting--;
            try
            {
                if (DateTime.UtcNow - request.QueuedAt > MaxQueueAge)
                {
                    logger.LogWarning("A queued password reset request expired before processing.");
                    continue;
                }

                await using var scope = scopes.CreateAsyncScope();
                var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
                await accounts.SendPasswordResetAsync(request.Email, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (AccountEmailException error)
            {
                logger.LogWarning("Password reset email could not be sent. Error {ErrorCode}.", error.ErrorCode);
            }
            catch (Exception)
            {
                logger.LogError("A queued password reset request failed.");
            }
            finally
            {
                lock (_gate) _pending.Remove(request.Email);
            }
        }
    }
}
