using System.Text;
using System.Text.Json;
using EduHub.Shared.Exceptions;
using EduHub.Shared.Middlewares;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace EduHub.Tests;

public class ExceptionMiddlewareTests
{
    [Theory]
    [InlineData(typeof(BadRequestException), 400)]
    [InlineData(typeof(UnauthorizedException), 401)]
    [InlineData(typeof(ForbiddenException), 403)]
    [InlineData(typeof(NotFoundException), 404)]
    [InlineData(typeof(ConflictException), 409)]
    public async Task App_exceptions_return_their_status_code(Type exceptionType, int expectedStatus)
    {
        Exception exception = exceptionType switch
        {
            var type when type == typeof(BadRequestException) => new BadRequestException("du lieu khong hop le"),
            var type when type == typeof(UnauthorizedException) => new UnauthorizedException(),
            var type when type == typeof(ForbiddenException) => new ForbiddenException(),
            var type when type == typeof(NotFoundException) => new NotFoundException(),
            var type when type == typeof(ConflictException) => new ConflictException(),
            _ => throw new ArgumentOutOfRangeException(nameof(exceptionType))
        };

        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var middleware = new GlobalExceptionMiddleware(
            _ => throw exception,
            NullLogger<GlobalExceptionMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(expectedStatus, context.Response.StatusCode);
        Assert.Equal("application/json", context.Response.ContentType);

        var body = await ReadBodyAsync(context);
        using var document = JsonDocument.Parse(body);
        Assert.False(document.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal(exception.Message, document.RootElement.GetProperty("message").GetString());
        Assert.DoesNotContain("stack", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Internal_exception_does_not_leak_details()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var middleware = new GlobalExceptionMiddleware(
            _ => throw new InvalidOperationException("DATABASE_PASSWORD=super-secret"),
            NullLogger<GlobalExceptionMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        var body = await ReadBodyAsync(context);

        Assert.Equal(500, context.Response.StatusCode);
        Assert.Equal("application/json", context.Response.ContentType);
        Assert.DoesNotContain("DATABASE_PASSWORD", body);
        Assert.DoesNotContain("super-secret", body);
        Assert.DoesNotContain("InvalidOperationException", body);
        Assert.DoesNotContain("StackTrace", body);
        using var document = JsonDocument.Parse(body);
        Assert.False(document.RootElement.GetProperty("success").GetBoolean());
        Assert.Equal("Đã xảy ra lỗi hệ thống nội bộ. Vui lòng thử lại sau.",
            document.RootElement.GetProperty("message").GetString());
    }

    private static async Task<string> ReadBodyAsync(HttpContext context)
    {
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body, Encoding.UTF8, leaveOpen: true);
        return await reader.ReadToEndAsync();
    }
}
