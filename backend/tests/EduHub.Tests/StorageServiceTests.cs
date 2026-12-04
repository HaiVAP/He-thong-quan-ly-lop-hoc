using EduHub.Api.Modules.Storage;
using Microsoft.Extensions.Configuration;

namespace EduHub.Tests;

public class StorageServiceTests
{
    [Fact]
    public async Task Upload_key_has_expected_format_and_presigned_url_expires_in_15_minutes()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Storage:Minio:InternalEndpoint"] = "http://localhost:9000",
                ["Storage:Minio:PublicEndpoint"] = "http://localhost:9000",
                ["Storage:Minio:AccessKey"] = "test",
                ["Storage:Minio:SecretKey"] = "test-secret",
                ["Storage:Minio:BucketName"] = "test-bucket"
            })
            .Build();

        var service = new StorageService(configuration);
        var before = DateTime.UtcNow;

        var result = await service.GeneratePresignedUploadUrlAsync("Lecture Notes.pdf", "application/pdf", 1024);

        Assert.Matches(@"^\d{8}/[0-9a-f]{16}_Lecture_Notes\.pdf$", result.FileKey);
        Assert.Equal("PUT", result.Method);
        Assert.Contains("test-bucket", result.UploadUrl);
        Assert.Contains(result.FileKey.Split('/')[0], result.UploadUrl);
        Assert.Contains("Lecture", result.UploadUrl);
        Assert.InRange(result.ExpiresAt, before.AddMinutes(14), before.AddMinutes(16));
    }

    [Fact]
    public async Task Download_url_has_requested_expiry_and_is_signed()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Storage:Minio:PublicEndpoint"] = "http://localhost:9000"
            })
            .Build();
        var service = new StorageService(configuration);

        var url = await service.GeneratePresignedDownloadUrlAsync(
            "20261128/test_document.pdf",
            "Test document.pdf",
            30,
            false);

        Assert.StartsWith("http://localhost:9000/", url);
        Assert.Contains("X-Amz-Expires=1800", url);
        Assert.Contains("X-Amz-Signature=", url);
        Assert.Contains("test_document", url);
    }
}
