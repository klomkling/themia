using Microsoft.Extensions.DependencyInjection;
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

    [Fact]
    public async Task RunOnceAsync_ShouldRecordTheSend_WhenTheMailerAnswersWithinTheShutdownGrace()
    {
        var doc = await _flow.IssuedAsync();
        using var shutdown = new CancellationTokenSource();
        _flow.Mailer.ThenAsync(async token =>
        {
            shutdown.Cancel();
            await Task.Delay(TimeSpan.FromMilliseconds(50), token);
            return TaxDocumentSendResult.Sent;
        });

        await Record.ExceptionAsync(() => _flow.Sender.RunOnceAsync(shutdown.Token));

        Assert.Equal(TaxDocumentState.Sent, (await _flow.GetAsync(doc.Id)).State);
    }

    [Fact]
    public async Task RunOnceAsync_ShouldStopAfterTheGraceAndKeepTheLease_WhenTheMailerNeverAnswers()
    {
        var flow = FlowWithGrace(TimeSpan.FromMilliseconds(100));
        var doc = await flow.IssuedAsync();
        using var shutdown = new CancellationTokenSource();
        flow.Mailer.ThenAsync(_ =>
        {
            shutdown.Cancel();
            return new TaskCompletionSource<TaxDocumentSendResult>().Task;
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => flow.Sender.RunOnceAsync(shutdown.Token).WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.Equal(0, (await flow.GetAsync(doc.Id)).Attempts);
        Assert.Equal(0, await flow.Sender.RunOnceAsync());
        flow.Clock.Advance(flow.Options.Lease + TimeSpan.FromSeconds(1));
        Assert.Equal(1, await flow.Sender.RunOnceAsync());
    }

    [Theory]
    [InlineData(false, TaxDocumentState.OriginalPrepared)]
    [InlineData(true, TaxDocumentState.Failed)]
    public async Task RunOnceAsync_ShouldRecordTheFailedAttempt_WhenTheMailerFailsAfterTheRunWasCancelled(
        bool permanent, TaxDocumentState expected)
    {
        var doc = await _flow.IssuedAsync();
        using var shutdown = new CancellationTokenSource();
        _flow.Mailer.ThenAsync(_ =>
        {
            shutdown.Cancel();
            return Task.FromResult(permanent ? TaxDocumentSendResult.Permanent("rejected") : TaxDocumentSendResult.Transient("busy"));
        });

        await Record.ExceptionAsync(() => _flow.Sender.RunOnceAsync(shutdown.Token));

        var after = await _flow.GetAsync(doc.Id);
        Assert.Equal((expected, 1), (after.State, after.Attempts));
        Assert.Equal(permanent ? 1 : 0, _flow.Failures.Failures.Count);
    }

    [Fact]
    public async Task RunOnceAsync_ShouldNotSend_WhenTheRunIsCancelledBeforeTheSendStarts()
    {
        await _flow.IssuedAsync();
        using var shutdown = new CancellationTokenSource();
        _flow.Store.BeforeBeginSend = () =>
        {
            shutdown.Cancel();
            return Task.CompletedTask;
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _flow.Sender.RunOnceAsync(shutdown.Token));

        Assert.Empty(_flow.Mailer.Sent);
    }

    [Fact]
    public async Task RunOnceAsync_ShouldNotWaitPastSendTimeout_WhenTheShutdownGraceIsLonger()
    {
        var flow = new Flow(new TaxDocumentSendOptions
        {
            RevenueDepartmentAddress = "rd@example.test",
            SendTimeout = TimeSpan.FromMilliseconds(300),
            ShutdownGrace = TimeSpan.FromHours(1),
        });
        var doc = await flow.IssuedAsync();
        using var shutdown = new CancellationTokenSource();
        flow.Mailer.ThenAsync(_ =>
        {
            shutdown.Cancel();
            return new TaskCompletionSource<TaxDocumentSendResult>().Task;
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => flow.Sender.RunOnceAsync(shutdown.Token).WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.Equal(0, (await flow.GetAsync(doc.Id)).Attempts);
    }

    [Fact]
    public async Task RunOnceAsync_ShouldLeaveTheRestOfTheBatchUntouched_WhenTheRunIsCancelled()
    {
        var first = await _flow.IssuedAsync("pay_1");
        var second = await _flow.IssuedAsync("pay_2");
        using var shutdown = new CancellationTokenSource();
        _flow.Mailer.ThenAsync(_ =>
        {
            shutdown.Cancel();
            return Task.FromResult(TaxDocumentSendResult.Sent);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _flow.Sender.RunOnceAsync(shutdown.Token));

        var sentId = Assert.Single(_flow.Mailer.Sent).DocumentId;
        Assert.Equal(TaxDocumentState.Sent, (await _flow.GetAsync(sentId)).State);
        var untouched = sentId == first.Id ? second : first;
        var after = await _flow.GetAsync(untouched.Id);
        Assert.Equal((untouched.State, 0), (after.State, after.Attempts));
        Assert.Empty(await _flow.Store.GetEvidenceAsync(untouched.Id));
    }

    [Fact]
    public void ShutdownGrace_ShouldBeRefused_WhenNegative()
    {
        Assert.Throws<InvalidOperationException>(() => Register(TimeSpan.FromMilliseconds(-1)));
        Register(TimeSpan.Zero);
    }

    private static void Register(TimeSpan grace) =>
        new ServiceCollection().AddThemiaETaxDocuments(o =>
        {
            o.RevenueDepartmentAddress = "rd@example.test";
            o.ShutdownGrace = grace;
        });

    private static Flow FlowWithGrace(TimeSpan grace) =>
        new(new TaxDocumentSendOptions { RevenueDepartmentAddress = "rd@example.test", ShutdownGrace = grace });
}
