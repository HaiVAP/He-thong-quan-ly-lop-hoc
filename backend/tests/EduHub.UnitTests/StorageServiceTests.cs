using EduHub.Api.Modules.Storage;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace EduHub.UnitTests;

public class StorageServiceTests
{
    private static StorageService CreateStorageService()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Storage:Minio:InternalEndpoint"] = "http://minio:9000",
                ["Storage:Minio:PublicEndpoint"] = "http://localhost:9000",
                ["Storage:Minio:AccessKey"] = "eduhub_minio",
                ["Storage:Minio:SecretKey"] = "eduhub_minio_secret_123",
                ["Storage:Minio:BucketName"] = "eduhub-bucket"
            })
            .Build();

        return new StorageService(config);
    }

    [Fact]
    public async Task GeneratePresignedUploadUrlAsync_ShouldReturnValidKeyAnd15MinutePutUrl()
    {
        var service = CreateStorageService();
        var before = DateTime.UtcNow;

        var result = await service.GeneratePresignedUploadUrlAsync("Bai Giang 01.pdf", "application/pdf", 1024);

        Assert.Matches(@"^\d{8}/[0-9a-f]{16}_Bai_Giang_01\.pdf$", result.FileKey);
        Assert.Equal("PUT", result.Method);
        Assert.InRange(result.ExpiresAt, before.AddMinutes(14), before.AddMinutes(16));
        Assert.StartsWith("http://localhost:9000/eduhub-bucket/", result.UploadUrl);
        Assert.Contains("X-Amz-Signature=", result.UploadUrl);
        Assert.Contains("X-Amz-Expires=", result.UploadUrl);
    }

    [Fact]
    public async Task GeneratePresignedDownloadUrlAsync_ShouldIncludeBucketAndContentDisposition()
    {
        var service = CreateStorageService();

        var downloadUrl = await service.GeneratePresignedDownloadUrlAsync(
            "20261204/1234567890abcdef_slide.pdf",
            "Slide Chuong 1.pdf",
            expiryMinutes: 30,
            inline: true);

        Assert.StartsWith("http://localhost:9000/eduhub-bucket/20261204/1234567890abcdef_slide.pdf", downloadUrl);
        Assert.Contains("X-Amz-Signature=", downloadUrl);
        Assert.Contains("X-Amz-Expires=1800", downloadUrl);
        Assert.Contains("response-content-disposition=", downloadUrl);
        Assert.Contains("inline", downloadUrl);
    }
}

