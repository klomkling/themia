using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Themia.ETax.Tests;

public sealed class DocumentRegistrationTests
{
    private sealed class StubNumbers : ITaxDocumentNumberSource
    {
        public Task<string> NextNumberAsync(System.Data.Common.DbTransaction tx, string sellerId, TaxDocumentKind kind, DateOnly issueDate, CancellationToken ct = default) =>
            Task.FromResult("N");
    }

    private sealed class StubMailer : ITaxDocumentMailer
    {
        public Task<TaxDocumentSendResult> SendAsync(TaxDocumentEmail email, CancellationToken ct = default) => Task.FromResult(TaxDocumentSendResult.Sent);
    }

    [Fact]
    public void AddThemiaETaxDocuments_ShouldResolveTheServiceAndTheSender_WhenTheAppSuppliesThePorts()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ITaxDocumentStore>(new InMemoryTaxDocumentStore());
        services.AddSingleton<ITaxDocumentNumberSource, StubNumbers>();
        services.AddSingleton<ITaxDocumentMailer, StubMailer>();
        services.AddThemiaETaxRendering();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");
        using var sp = services.BuildServiceProvider();

        Assert.NotNull(sp.GetRequiredService<TaxDocumentService>());
        Assert.NotNull(sp.GetRequiredService<TaxDocumentSender>());
        Assert.NotNull(sp.GetRequiredService<ITaxDocumentFailureHandler>());
    }

    [Fact]
    public void AddThemiaETaxDocuments_ShouldResolveFromAScope_WhenTheAppsStoreAndNumbersAreScoped_WithScopeValidationOn()
    {
        // A real app's store and number source hang off the request's connection or the ambient tenant, so they are scoped. A singleton
        // service holding them would be a captive dependency (and fails under ValidateScopes).
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<ITaxDocumentStore>(_ => new InMemoryTaxDocumentStore());
        services.AddScoped<ITaxDocumentNumberSource, StubNumbers>();
        services.AddScoped<ITaxDocumentMailer, StubMailer>();
        services.AddThemiaETaxRendering();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<TaxDocumentService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<TaxDocumentSender>());
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<TaxDocumentService>());
    }

    [Fact]
    public void AddThemiaETaxDocuments_ShouldFailAtRegistration_WhenTheRevenueDepartmentAddressIsMissing() =>
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddThemiaETaxDocuments(_ => { }));

    [Theory]
    [InlineData(0, "MaxAttempts")]
    [InlineData(-1, "BatchSize")]
    public void Options_ShouldRejectNonPositiveLimits(int value, string which)
    {
        var options = new TaxDocumentSendOptions { RevenueDepartmentAddress = "rd@example.test" };
        if (which == "MaxAttempts") options.MaxAttempts = value; else options.BatchSize = value;

        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddThemiaETaxDocuments(o =>
        {
            o.RevenueDepartmentAddress = options.RevenueDepartmentAddress;
            o.MaxAttempts = options.MaxAttempts;
            o.BatchSize = options.BatchSize;
        }));
    }

    [Fact]
    public void AddThemiaETaxDocuments_WithoutAnyRenderer_ShouldFailClosedWhenResolvingService()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ITaxDocumentStore>(new InMemoryTaxDocumentStore());
        services.AddSingleton<ITaxDocumentNumberSource, StubNumbers>();
        services.AddSingleton<ITaxDocumentMailer, StubMailer>();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");
        using var sp = services.BuildServiceProvider();

        Assert.False(sp.GetRequiredService<ITaxDocumentPdfRenderer>().Supports("1"));
        Assert.Null(sp.GetService<Themia.Pdf.IVersionedPdfRenderer>());
        Assert.Throws<InvalidOperationException>(() => sp.GetRequiredService<TaxDocumentService>());
    }

    [Fact]
    public void AddThemiaETaxDocuments_BeforeAddThemiaETaxRendering_WithoutTypst_ShouldResolveLegacyRenderer()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<ITaxDocumentStore>(new InMemoryTaxDocumentStore());
        services.AddSingleton<ITaxDocumentNumberSource, StubNumbers>();
        services.AddSingleton<ITaxDocumentMailer, StubMailer>();
        services.AddThemiaETaxDocuments(o => o.RevenueDepartmentAddress = "rd@example.test");
        services.AddThemiaETaxRendering();
        using var sp = services.BuildServiceProvider();

        var renderer = sp.GetRequiredService<ITaxDocumentPdfRenderer>();
        Assert.IsType<TaxDocumentRenderer>(renderer);
        Assert.True(renderer.Supports("1"));
        Assert.True(renderer.Supports("6"));
        Assert.NotNull(sp.GetRequiredService<TaxDocumentService>());
    }
}
