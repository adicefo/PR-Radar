using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using PrRadar.Api.Database;

namespace PrRadar.Tests.Database;

public sealed class DatabaseUnavailableExceptionHandlerTests
{
    // What a stopped database looks like after EF Core has wrapped it.
    private static readonly Exception Unreachable = new InvalidOperationException(
        "transient failure",
        new NpgsqlException("Failed to connect", new System.Net.Sockets.SocketException()));

    [Fact]
    public async Task ApiRequest_Gets503WithoutExceptionDetails()
    {
        var context = NewContext("application/json");

        var handled = await HandleAsync(context, Unreachable);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.Contains("temporarily unavailable", body);
        Assert.DoesNotContain("Failed to connect", body);
    }

    [Fact]
    public async Task PageNavigation_IsRedirectedToTheApp()
    {
        var context = NewContext("text/html,application/xhtml+xml");

        var handled = await HandleAsync(context, Unreachable);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status302Found, context.Response.StatusCode);
        Assert.Equal("/", context.Response.Headers.Location);
    }

    [Fact]
    public async Task OtherErrors_AreLeftToTheNextHandler()
    {
        var handled = await HandleAsync(NewContext("application/json"), new InvalidOperationException("bug"));

        Assert.False(handled);
    }

    private static DefaultHttpContext NewContext(string accept)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Headers.Accept = accept;
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static async Task<bool> HandleAsync(HttpContext context, Exception exception)
    {
        await using var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        context.RequestServices = services;
        var handler = new DatabaseUnavailableExceptionHandler(
            services.GetRequiredService<IProblemDetailsService>(),
            NullLogger<DatabaseUnavailableExceptionHandler>.Instance);

        return await handler.TryHandleAsync(context, exception, CancellationToken.None);
    }
}
