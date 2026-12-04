using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Themia.Conversations.Internal;
using Themia.Imaging;
using Themia.Storage;
using Themia.Storage.AspNetCore;
using Themia.Storage.Local;
using Xunit;

namespace Themia.Conversations.IntegrationTests;

/// <summary>
/// An attachment posted to a conversation, downloaded through the link <c>OpenAsync</c> returns, with the real local
/// storage provider and endpoint (coord #0256). Storage behaviour does not depend on the engine, so one engine is enough.
/// </summary>
[Collection(PostgresConversationCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ConversationLocalStorageTests(PostgresConversationFixture fixture)
{
    private const string SigningKey = "test-signing-key-that-is-long-enough-for-hmac";
    private const string Mount = "/storage";

    private sealed class AllowAll : IConversationAccessPolicy
    {
        public ValueTask<bool> CanAsync(ConversationActor actor, ConversationTarget target, ConversationAction action, CancellationToken cancellationToken = default) => ValueTask.FromResult(true);
    }

    [Fact]
    public async Task OpenedLink_ShouldDownloadTheFile_AsAnAttachmentWithItsName()
    {
        var root = Path.Combine(Path.GetTempPath(), "themia-conversations-local-" + Guid.NewGuid().ToString("N"));
        try
        {
            var storage = new LocalStorageProvider(new LocalStorageOptions { RootPath = root, SigningKey = SigningKey });
            using var host = await StartAsync(storage);
            using var client = host.GetTestClient();
            var service = new ConversationService(fixture.Dialect, new ConversationOptions(), new AllowAll(), new DefaultConversationEventSink(TimeProvider.System), new RegexConversationMasker(), TimeProvider.System, NullLogger<ConversationService>.Instance, storage, new SkiaImageProcessor(Options.Create(new ImageProcessingOptions())));
            var tenant = "t-" + Guid.NewGuid().ToString("N");
            var alice = new ConversationActor(ConversationActorKind.Member, "alice");
            var conversation = (await service.OpenAsync(alice, tenant, new ConversationSubject("booking", "B-1"))).ConversationId!.Value;
            await service.JoinAsync(alice, tenant, conversation, "Alice");
            byte[] pdf = [.. "%PDF-1.7\n"u8, .. new byte[500]];
            await service.PostAsync(alice, tenant, conversation, new PostMessage("m1", "x"), [new AttachmentUpload("แปลน.pdf", "application/pdf", new MemoryStream(pdf))]);
            var id = (await service.ListAsync(alice, tenant, conversation, 0, 10)).Messages[0].Attachments[0].Id;

            var link = (await service.OpenAsync(alice, tenant, conversation, id)).Url!;
            using var response = await client.GetAsync($"{Mount}/{link}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(pdf, await response.Content.ReadAsByteArrayAsync());
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
            Assert.Equal("แปลน.pdf", response.Content.Headers.ContentDisposition?.FileNameStar);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static Task<IHost> StartAsync(IStorageProvider storage) =>
        new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddSingleton(TimeProvider.System);
                    services.AddSingleton(storage);
                    services.AddSingleton(new LocalUrlSigner(SigningKey));
                })
                .Configure(app => app.UseRouting().UseEndpoints(endpoints => endpoints.MapThemiaLocalStorage(Mount))))
            .StartAsync();
}
