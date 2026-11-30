using System.Security.Cryptography;
using System.Text;

using SmartMeter.Model;
using SmartMeter.Server.Services;

using Xunit;

namespace SmartMeter.Server.Tests.Services;

public sealed class TokenServiceTests
{
    [Fact]
    public async Task IssueAsync_ValidMeterId_ReturnsTokenForMeter()
    {
        // Arrange
        TokenService service = new(CreateConfig());

        DateTimeOffset beforeIssue = DateTimeOffset.UtcNow;

        // Act
        TokenResponse? token =
            await service.IssueAsync("METER001");

        DateTimeOffset afterIssue = DateTimeOffset.UtcNow;

        // Assert
        Assert.NotNull(token);
        Assert.Equal("METER001", token.MeterId);
        Assert.NotEmpty(token.AccessToken);

        Assert.InRange(
            token.ExpiresAt,
            beforeIssue.AddHours(1).AddSeconds(-1),
            afterIssue.AddHours(1).AddSeconds(1));
    }

    [Fact]
    public async Task IssueAsync_CreatesSixtyFourCharacterHexadecimalToken()
    {
        // Arrange
        TokenService service = new(CreateConfig());

        // Act
        TokenResponse? response =
            await service.IssueAsync("METER001");

        // Assert
        Assert.NotNull(response);
        Assert.Equal(64, response.AccessToken.Length);

        Assert.All(
            response.AccessToken,
            character => Assert.True(
                Uri.IsHexDigit(character),
                $"Character '{character}' is not hexadecimal."));
    }

    [Fact]
    public async Task ValidateAsync_IssuedToken_ReturnsCorrectClaims()
    {
        // Arrange
        TokenService service = new(CreateConfig());

        TokenResponse? token =
            await service.IssueAsync("METER001");

        Assert.NotNull(token);

        // Act
        TokenClaims? claims =
            await service.ValidateAsync(token.AccessToken);

        // Assert
        Assert.NotNull(claims);
        Assert.Equal("METER001", claims.MeterId);
        Assert.Equal(token.ExpiresAt, claims.ExpiresAt);
    }

    [Fact]
    public async Task ValidateAsync_UnknownToken_ReturnsNull()
    {
        // Arrange
        TokenService service = new(CreateConfig());

        // Act
        TokenClaims? claims =
            await service.ValidateAsync("unknown-token");

        // Assert
        Assert.Null(claims);
    }

    [Fact]
    public async Task IssueAsync_MultipleTokens_GeneratesUniqueTokens()
    {
        // Arrange
        TokenService service = new(CreateConfig());

        // Act
        TokenResponse? first =
            await service.IssueAsync("METER001");

        TokenResponse? second =
            await service.IssueAsync("METER001");

        // Assert
        Assert.NotNull(first);
        Assert.NotNull(second);

        Assert.NotEqual(
            first.AccessToken,
            second.AccessToken);
    }

    [Fact]
    public async Task ValidateAsync_ExpiredToken_ReturnsNull()
    {
        // Arrange
        AuthConfig expiredConfig = CreateConfig(
            tokenLifetime: TimeSpan.FromSeconds(-1));

        TokenService service = new(expiredConfig);

        TokenResponse? token =
            await service.IssueAsync("METER001");

        Assert.NotNull(token);

        // Act
        TokenClaims? claims =
            await service.ValidateAsync(token.AccessToken);

        // Assert
        Assert.Null(claims);
    }

    [Fact]
    public void IsAdminToken_CorrectToken_ReturnsTrue()
    {
        // Arrange
        const string adminToken = "valid-admin-token";

        TokenService service = new(
            CreateConfig(adminToken: adminToken));

        // Act
        bool result = service.IsAdminToken(adminToken);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void IsAdminToken_IncorrectToken_ReturnsFalse()
    {
        // Arrange
        TokenService service = new(
            CreateConfig(adminToken: "valid-admin-token"));

        // Act
        bool result =
            service.IsAdminToken("incorrect-admin-token");

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void IsAdminToken_MissingAdminConfiguration_ReturnsFalse()
    {
        // Arrange
        TokenService service = new(
            CreateConfig(adminToken: null));

        // Act
        bool result =
            service.IsAdminToken("any-admin-token");

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task ValidateAsync_TokenFromDifferentService_ReturnsNull()
    {
        // Arrange
        TokenService firstService = new(CreateConfig());
        TokenService secondService = new(CreateConfig());

        TokenResponse? token =
            await firstService.IssueAsync("METER001");

        Assert.NotNull(token);

        // Act
        TokenClaims? claims =
            await secondService.ValidateAsync(token.AccessToken);

        // Assert
        Assert.Null(claims);
    }

    private static AuthConfig CreateConfig(
        string? adminToken = null,
        TimeSpan? tokenLifetime = null)
    {
        byte[]? adminTokenHash = adminToken is null
            ? null
            : SHA256.HashData(
                Encoding.UTF8.GetBytes(adminToken));

        return new AuthConfig(
            clientSecretHash: null,
            adminTokenHash: adminTokenHash,
            tokenLifetime: tokenLifetime ?? TimeSpan.FromHours(1));
    }
}