using System.Text.Json;
using EduHub.Shared.Exceptions;
using EduHub.Shared.Middlewares;
using EduHub.Shared.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace EduHub.UnitTests;

public class GlobalExceptionMiddlewareTests
{
    private static async Task<(int StatusCode, ApiResponse? Body)> InvokeWithExceptionAsync(Exception exception)
    {
        var middleware = new GlobalExceptionMiddleware(
            _ => throw exception,
            Mock.Of<ILogger<GlobalExceptionMiddleware>>());

        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        var json = await new StreamReader(context.Response.Body).ReadToEndAsync();
        var body = JsonSerializer.Deserialize<ApiResponse>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        return (context.Response.StatusCode, body);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(409)]
    public async Task InvokeAsync_AppExceptions_ShouldReturnExpectedStatusCode(int expectedStatus)
    {
        Exception ex = expectedStatus switch
        {
            400 => new BadRequestException("Dữ liệu không hợp lệ"),
            401 => new UnauthorizedException("Chưa xác thực"),
            403 => new ForbiddenException("Không có quyền"),
            404 => new NotFoundException("Không tìm thấy"),
            409 => new ConflictException("Xung đột dữ liệu"),
            _ => throw new ArgumentOutOfRangeException(nameof(expectedStatus))
        };

        var (statusCode, body) = await InvokeWithExceptionAsync(ex);

        Assert.Equal(expectedStatus, statusCode);
        Assert.NotNull(body);
        Assert.False(body.Success);
        Assert.Equal(ex.Message, body.Message);
    }

    [Fact]
    public async Task InvokeAsync_UnhandledException_ShouldReturn500WithoutLeakingInternalDetails()
    {
        const string secretInternalError = "NpgsqlException: Password authentication failed for Host=db;Password=secret123";
        var (statusCode, body) = await InvokeWithExceptionAsync(new Exception(secretInternalError));

        Assert.Equal(500, statusCode);
        Assert.NotNull(body);
        Assert.False(body.Success);
        Assert.Equal("Đã xảy ra lỗi hệ thống nội bộ. Vui lòng thử lại sau.", body.Message);
        Assert.DoesNotContain("secret123", body.Message);
        Assert.DoesNotContain("NpgsqlException", body.Message);
        Assert.Null(body.Errors);
    }
}

