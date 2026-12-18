// M03: local file store security + behavior (A6, INV-001/018): allowlist, size cap,
// traversal-proof keys, tenant-prefixed isolation, idempotent delete. Real temp roots per test.

using System.Security.Cryptography;
using DentalLab.Application.Files;
using Microsoft.Extensions.DependencyInjection;
using DentalLab.Application.Files.Ports;

namespace DentalLab.IntegrationTests;

[Collection("database")]
public sealed class FileStoreTests : IClassFixture<TestDatabase>
{
    private static readonly byte[] PngBytes =
        [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. new byte[100]];

    private static (Microsoft.Extensions.DependencyInjection.ServiceProvider Root, IFileStore Store, TestOptions Options)
        BuildStore(long maxBytes = 4096)
    {
        var options = new TestOptions { MaxBytes = maxBytes };
        var root = TestServices.Build(options);
        return (root, root.GetRequiredService<IFileStore>(), options);
    }

    [Fact]
    public async Task Round_trip_preserves_bytes_and_hash()
    {
        var (root, store, _) = BuildStore();
        using (root)
        {
            var tenant = Guid.NewGuid();
            using var content = new MemoryStream(PngBytes);
            var stored = await store.StoreAsync(content, "image/png", "scan.png", tenant);
            Assert.True(stored.IsSuccess);
            Assert.Equal(PngBytes.Length, stored.Value.SizeBytes);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(PngBytes)), stored.Value.Sha256);

            var opened = await store.OpenReadAsync(stored.Value.Key, tenant);
            Assert.True(opened.IsSuccess);
            using var file = opened.Value;
            using var ms = new MemoryStream();
            await file.Content.CopyToAsync(ms);
            Assert.Equal(PngBytes, ms.ToArray());
        }
    }

    [Fact]
    public async Task Traversal_names_never_escape_the_root()
    {
        var (root, store, options) = BuildStore();
        using (root)
        {
            var tenant = Guid.NewGuid();
            using var content = new MemoryStream(PngBytes);
            var stored = await store.StoreAsync(content, "image/png", "../../evil.png", tenant);

            Assert.True(stored.IsSuccess);
            Assert.DoesNotContain("..", stored.Value.Key);
            var full = Path.GetFullPath(Path.Combine(options.FileRoot, stored.Value.Key.Replace('/', Path.DirectorySeparatorChar)));
            Assert.StartsWith(Path.GetFullPath(options.FileRoot) + Path.DirectorySeparatorChar, full);
        }
    }

    [Fact]
    public async Task Disallowed_content_type_is_rejected()
    {
        var (root, store, _) = BuildStore();
        using (root)
        {
            using var content = new MemoryStream([1, 2, 3]);
            var result = await store.StoreAsync(content, "application/x-msdownload", "tool.exe", Guid.NewGuid());

            Assert.True(result.IsFailure);
            Assert.Equal("validation", result.Error.Code);
        }
    }

    [Fact]
    public async Task Oversize_is_rejected_with_no_partial_left_behind()
    {
        var (root, store, options) = BuildStore(maxBytes: 64);
        using (root)
        {
            using var content = new MemoryStream(new byte[200]);
            var result = await store.StoreAsync(content, "text/plain", "big.txt", Guid.NewGuid());

            Assert.True(result.IsFailure);
            var leftovers = Directory.Exists(options.FileRoot)
                ? Directory.GetFiles(options.FileRoot, "*", SearchOption.AllDirectories)
                : [];
            Assert.Empty(leftovers);
        }
    }

    [Fact]
    public async Task Missing_and_foreign_tenant_keys_return_not_found()
    {
        var (root, store, _) = BuildStore();
        using (root)
        {
            var tenantA = Guid.NewGuid();
            using var content = new MemoryStream(PngBytes);
            var stored = await store.StoreAsync(content, "image/png", "a.png", tenantA);
            Assert.True(stored.IsSuccess);

            var missing = await store.OpenReadAsync("deadbeef/missing", tenantA);
            Assert.True(missing.IsFailure);
            Assert.Equal("not-found", missing.Error?.Code);

            var foreign = await store.OpenReadAsync(stored.Value.Key, Guid.NewGuid());
            Assert.True(foreign.IsFailure);
            Assert.Equal("not-found", foreign.Error?.Code);
        }
    }

    [Fact]
    public async Task Delete_is_idempotent()
    {
        var (root, store, _) = BuildStore();
        using (root)
        {
            var tenant = Guid.NewGuid();
            Assert.True((await store.DeleteAsync("nothing/here", tenant)).IsSuccess);

            using var content = new MemoryStream(PngBytes);
            var stored = await store.StoreAsync(content, "image/png", "a.png", tenant);
            Assert.True((await store.DeleteAsync(stored.Value.Key, tenant)).IsSuccess);
            var reopened = await store.OpenReadAsync(stored.Value.Key, tenant);
            Assert.True(reopened.IsFailure);
            Assert.Equal("not-found", reopened.Error?.Code);
        }
    }
}
