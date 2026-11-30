using System.Security.Cryptography;
using System.Text;
using Moq;
using SmartMeter.Model;
using SmartMeter.Server.Services;
using Xunit;

namespace SmartMeter.Server.Tests.Services;

public sealed class AuthenticationExchangeTests
{
    private const string ValidClientSecret = "valid-client-secret";

    [Fact]
    public async Task RequestTokenAsync_ValidCredentials_ReturnsToken()
    {
        // Arrange
        AuthConfig config = CreateAuthConfig(ValidClientSecret);
        Mock<ITokenService> tokens = new();

        TokenResponse expectedToken = CreateToken("METER001");

        tokens
            .Setup(service => service.IssueAsync(
                "METER001",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedToken);

        AuthenticationExchange exchange = new(
            config,
            tokens.Object);

        MeterTokenRequest request = CreateRequest(
            "METER001",
            ValidClientSecret);

        // Act
        TokenOutcome outcome =
            await exchange.RequestTokenAsync(request);

        // Assert
        Assert.Same(expectedToken, outcome.Token);
        Assert.Null(outcome.Error);

        tokens.Verify(
            service => service.IssueAsync(
                "METER001",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RequestTokenAsync_IncorrectSecret_ReturnsUnauthorized()
    {
        // Arrange
        AuthConfig config = CreateAuthConfig(ValidClientSecret);
        Mock<ITokenService> tokens = new();

        AuthenticationExchange exchange = new(
            config,
            tokens.Object);

        MeterTokenRequest request = CreateRequest(
            "METER001",
            "incorrect-secret");

        // Act
        TokenOutcome outcome =
            await exchange.RequestTokenAsync(request);

        // Assert
        Assert.Null(outcome.Token);
        Assert.NotNull(outcome.Error);
        Assert.Equal(401, outcome.Error.Status);
        Assert.Equal(
            "credentials not accepted",
            outcome.Error.Reason);

        tokens.Verify(
            service => service.IssueAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public async Task RequestTokenAsync_InvalidMeterId_ReturnsUnauthorized(
        string meterId)
    {
        // Arrange
        AuthConfig config = CreateAuthConfig(ValidClientSecret);
        Mock<ITokenService> tokens = new();

        AuthenticationExchange exchange = new(
            config,
            tokens.Object);

        MeterTokenRequest request = CreateRequest(
            meterId,
            ValidClientSecret);

        // Act
        TokenOutcome outcome =
            await exchange.RequestTokenAsync(request);

        // Assert
        Assert.Null(outcome.Token);
        Assert.NotNull(outcome.Error);
        Assert.Equal(401, outcome.Error.Status);
        Assert.Equal(
            "credentials not accepted",
            outcome.Error.Reason);

        tokens.Verify(
            service => service.IssueAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RequestTokenAsync_MeterIdAtMaximumLength_ReturnsToken()
    {
        // Arrange
        string meterId = new('M', 128);

        AuthConfig config = CreateAuthConfig(ValidClientSecret);
        Mock<ITokenService> tokens = new();

        TokenResponse expectedToken = CreateToken(meterId);

        tokens
            .Setup(service => service.IssueAsync(
                meterId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedToken);

        AuthenticationExchange exchange = new(
            config,
            tokens.Object);

        MeterTokenRequest request = CreateRequest(
            meterId,
            ValidClientSecret);

        // Act
        TokenOutcome outcome =
            await exchange.RequestTokenAsync(request);

        // Assert
        Assert.Same(expectedToken, outcome.Token);
        Assert.Null(outcome.Error);
    }

    [Fact]
    public async Task RequestTokenAsync_MeterIdAboveMaximumLength_ReturnsUnauthorized()
    {
        // Arrange
        string meterId = new('M', 129);

        AuthConfig config = CreateAuthConfig(ValidClientSecret);
        Mock<ITokenService> tokens = new();

        AuthenticationExchange exchange = new(
            config,
            tokens.Object);

        MeterTokenRequest request = CreateRequest(
            meterId,
            ValidClientSecret);

        // Act
        TokenOutcome outcome =
            await exchange.RequestTokenAsync(request);

        // Assert
        Assert.Null(outcome.Token);
        Assert.NotNull(outcome.Error);
        Assert.Equal(401, outcome.Error.Status);

        tokens.Verify(
            service => service.IssueAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RequestTokenAsync_EmptySecret_ReturnsUnauthorized()
    {
        // Arrange
        AuthConfig config = CreateAuthConfig(ValidClientSecret);
        Mock<ITokenService> tokens = new();

        AuthenticationExchange exchange = new(
            config,
            tokens.Object);

        MeterTokenRequest request = CreateRequest(
            "METER001",
            string.Empty);

        // Act
        TokenOutcome outcome =
            await exchange.RequestTokenAsync(request);

        // Assert
        Assert.Null(outcome.Token);
        Assert.NotNull(outcome.Error);
        Assert.Equal(401, outcome.Error.Status);

        tokens.Verify(
            service => service.IssueAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RequestTokenAsync_SecretAboveMaximumLength_ReturnsUnauthorized()
    {
        // Arrange
        string longSecret = new('S', 513);

        AuthConfig config = CreateAuthConfig(ValidClientSecret);
        Mock<ITokenService> tokens = new();

        AuthenticationExchange exchange = new(
            config,
            tokens.Object);

        MeterTokenRequest request = CreateRequest(
            "METER001",
            longSecret);

        // Act
        TokenOutcome outcome =
            await exchange.RequestTokenAsync(request);

        // Assert
        Assert.Null(outcome.Token);
        Assert.NotNull(outcome.Error);
        Assert.Equal(401, outcome.Error.Status);

        tokens.Verify(
            service => service.IssueAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task RequestTokenAsync_TokenServiceCannotIssueToken_ReturnsServiceUnavailable()
    {
        // Arrange
        AuthConfig config = CreateAuthConfig(ValidClientSecret);
        Mock<ITokenService> tokens = new();

        tokens
            .Setup(service => service.IssueAsync(
                "METER001",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((TokenResponse?)null);

        AuthenticationExchange exchange = new(
            config,
            tokens.Object);

        MeterTokenRequest request = CreateRequest(
            "METER001",
            ValidClientSecret);

        // Act
        TokenOutcome outcome =
            await exchange.RequestTokenAsync(request);

        // Assert
        Assert.Null(outcome.Token);
        Assert.NotNull(outcome.Error);
        Assert.Equal(503, outcome.Error.Status);
        Assert.Equal("try again later", outcome.Error.Reason);
    }

    [Fact]
    public async Task RequestTokenAsync_ForwardsCancellationToken()
    {
        // Arrange
        using CancellationTokenSource source = new();
        CancellationToken cancellationToken = source.Token;

        AuthConfig config = CreateAuthConfig(ValidClientSecret);
        Mock<ITokenService> tokens = new();

        TokenResponse expectedToken = CreateToken("METER001");

        tokens
            .Setup(service => service.IssueAsync(
                "METER001",
                cancellationToken))
            .ReturnsAsync(expectedToken);

        AuthenticationExchange exchange = new(
            config,
            tokens.Object);

        MeterTokenRequest request = CreateRequest(
            "METER001",
            ValidClientSecret);

        // Act
        await exchange.RequestTokenAsync(
            request,
            cancellationToken);

        // Assert
        tokens.Verify(
            service => service.IssueAsync(
                "METER001",
                cancellationToken),
            Times.Once);
    }

    private static AuthConfig CreateAuthConfig(
        string clientSecret)
    {
        byte[] clientSecretHash = SHA256.HashData(
            Encoding.UTF8.GetBytes(clientSecret));

        return new AuthConfig(
            clientSecretHash: clientSecretHash,
            adminTokenHash: null,
            tokenLifetime: TimeSpan.FromHours(1));
    }

    private static MeterTokenRequest CreateRequest(
        string meterId,
        string clientSecret)
    {
        return new MeterTokenRequest
        {
            MeterId = meterId,
            ClientSecret = clientSecret,
        };
    }

    private static TokenResponse CreateToken(
        string meterId)
    {
        return new TokenResponse
        {
            AccessToken = "test-access-token",
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(1),
            MeterId = meterId,
        };
    }
}