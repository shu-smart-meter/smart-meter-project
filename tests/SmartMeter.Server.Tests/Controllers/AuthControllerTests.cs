using Microsoft.AspNetCore.Mvc;

using Moq;

using SmartMeter.Model;
using SmartMeter.Server.Controllers;
using SmartMeter.Server.Responses;
using SmartMeter.Server.Services;

using Xunit;

namespace SmartMeter.Server.Tests.Controllers;

public sealed class AuthControllerTests
{
    [Fact]
    public async Task RequestToken_SuccessfulOutcome_ReturnsToken()
    {
        // Arrange
        MeterTokenRequest request = CreateRequest();

        TokenResponse expectedToken = new()
        {
            AccessToken = "test-access-token",
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(1),
            MeterId = "METER001",
        };

        Mock<IAuthenticationExchange> exchange = new();

        exchange
            .Setup(value => value.RequestTokenAsync(
                request,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TokenOutcome
            {
                Token = expectedToken,
            });

        AuthController controller = new(exchange.Object);

        // Act
        ObjectResult result = await controller.RequestToken(
            request,
            CancellationToken.None);

        // Assert
        Assert.Same(expectedToken, result.Value);
        Assert.Null(result.StatusCode);

        exchange.Verify(
            value => value.RequestTokenAsync(
                request,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RequestToken_UnauthorizedOutcome_Returns401Response()
    {
        // Arrange
        MeterTokenRequest request = CreateRequest();

        Mock<IAuthenticationExchange> exchange = new();

        exchange
            .Setup(value => value.RequestTokenAsync(
                request,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TokenOutcome
            {
                Error = new AuthError
                {
                    Status = 401,
                    Reason = "credentials not accepted",
                },
            });

        AuthController controller = new(exchange.Object);

        // Act
        ObjectResult result = await controller.RequestToken(
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal(401, result.StatusCode);

        ApiResponse<ApiError> response =
            Assert.IsType<ApiResponse<ApiError>>(result.Value);

        Assert.False(response.Ok);
        Assert.Equal(401, response.Status);
        Assert.Equal(
            ApiErrorCode.Unauthorized,
            response.Response.Error);

        Assert.Equal(
            "credentials not accepted",
            response.Response.Message);
    }

    [Fact]
    public async Task RequestToken_ServiceUnavailableOutcome_Returns503Response()
    {
        // Arrange
        MeterTokenRequest request = CreateRequest();

        Mock<IAuthenticationExchange> exchange = new();

        exchange
            .Setup(value => value.RequestTokenAsync(
                request,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TokenOutcome
            {
                Error = new AuthError
                {
                    Status = 503,
                    Reason = "try again later",
                },
            });

        AuthController controller = new(exchange.Object);

        // Act
        ObjectResult result = await controller.RequestToken(
            request,
            CancellationToken.None);

        // Assert
        Assert.Equal(503, result.StatusCode);

        ApiResponse<ApiError> response =
            Assert.IsType<ApiResponse<ApiError>>(result.Value);

        Assert.False(response.Ok);
        Assert.Equal(503, response.Status);
        Assert.Equal(
            ApiErrorCode.ServiceUnavailable,
            response.Response.Error);

        Assert.Equal(
            "try again later",
            response.Response.Message);
    }

    [Fact]
    public async Task RequestToken_ForwardsCancellationToken()
    {
        // Arrange
        using CancellationTokenSource source = new();
        CancellationToken cancellationToken = source.Token;

        MeterTokenRequest request = CreateRequest();

        TokenResponse expectedToken = new()
        {
            AccessToken = "test-access-token",
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(1),
            MeterId = "METER001",
        };

        Mock<IAuthenticationExchange> exchange = new();

        exchange
            .Setup(value => value.RequestTokenAsync(
                request,
                cancellationToken))
            .ReturnsAsync(new TokenOutcome
            {
                Token = expectedToken,
            });

        AuthController controller = new(exchange.Object);

        // Act
        await controller.RequestToken(
            request,
            cancellationToken);

        // Assert
        exchange.Verify(
            value => value.RequestTokenAsync(
                request,
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task RequestToken_MissingTokenAndError_ThrowsIOException()
    {
        // Arrange
        MeterTokenRequest request = CreateRequest();

        Mock<IAuthenticationExchange> exchange = new();

        exchange
            .Setup(value => value.RequestTokenAsync(
                request,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TokenOutcome());

        AuthController controller = new(exchange.Object);

        // Act
        IOException exception =
            await Assert.ThrowsAsync<IOException>(
                () => controller.RequestToken(
                    request,
                    CancellationToken.None));

        // Assert
        Assert.Equal("token missing", exception.Message);
    }

    private static MeterTokenRequest CreateRequest()
    {
        return new MeterTokenRequest
        {
            MeterId = "METER001",
            ClientSecret = "valid-client-secret",
        };
    }
}