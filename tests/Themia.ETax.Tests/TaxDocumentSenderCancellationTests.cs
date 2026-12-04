using Xunit;

namespace Themia.ETax.Tests;

public sealed class TaxDocumentSenderCancellationTests
{
    private readonly Flow _flow = new();

    [Fact]
    public async Task RunOnceAsync_ShouldNotSendAgain_WhenTheRunIsCancelledAfterTheProviderAccepted()
    {
        var doc = await _flow.IssuedAsync();
        using var shutdown = new CancellationTokenSource();
        _flow.Mailer.ThenAsync(_ =>
        {
            shutdown.Cancel();
            return Task.FromResult(TaxDocumentSendResult.Sent);
        });

        // Recorded, not thrown, so a lost mark shows up below as the second email.
        await Record.ExceptionAsync(() => _flow.Sender.RunOnceAsync(shutdown.Token));
        _flow.Clock.Advance(_flow.Options.Lease + TimeSpan.FromSeconds(1));

        Assert.Equal(0, await _flow.Sender.RunOnceAsync());
        Assert.Single(_flow.Mailer.Sent);
        Assert.Equal(TaxDocumentState.Sent, (await _flow.GetAsync(doc.Id)).State);
    }
}
