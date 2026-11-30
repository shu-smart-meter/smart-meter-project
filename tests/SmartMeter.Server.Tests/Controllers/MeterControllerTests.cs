using System.Security.Claims;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Moq;

using SmartMeter.Model;
using SmartMeter.Server.Controllers;
using SmartMeter.Server.Responses;
using SmartMeter.Server.Services;
using SmartMeter.Server.Storage;

using Xunit;

namespace SmartMeter.Server.Tests.Controllers;

public sealed class MetersControllerTests
{
    [Fact]
    public async Task List_AdminUser_ReturnsAllMeterIds()
    {
        // Arrange
        IReadOnlyList<string> expectedMeterIds =
            new[] { "METER001", "METER002" };

        Mock<IReadingStore> store = new();

        store
            .Setup(value => value.GetMeterIdsAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedMeterIds);

        Mock<IBillingService> billing = new();

        MetersController controller = CreateController(
            store.Object,
            billing.Object,
            CreateUser("admin", "admin"));

        // Act
        ObjectResult result = await controller.List(
            CancellationToken.None);

        // Assert
        Assert.Same(expectedMeterIds, result.Value);

        store.Verify(
            value => value.GetMeterIdsAsync(
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Readings_MeterRequestsOwnReadings_ReturnsReadings()
    {
        // Arrange
        IReadOnlyList<Reading> expectedReadings =
            new List<Reading>
            {
                CreateReading("METER001", 0.25m),
                CreateReading("METER001", 0.50m),
            };

        Mock<IReadingStore> store = new();

        store
            .Setup(value => value.GetReadingsAsync(
                "METER001",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedReadings);

        Mock<IBillingService> billing = new();

        MetersController controller = CreateController(
            store.Object,
            billing.Object,
            CreateUser("METER001", "meter"));

        // Act
        ObjectResult result = await controller.Readings(
            "METER001",
            CancellationToken.None);

        // Assert
        Assert.Same(expectedReadings, result.Value);
        Assert.Null(result.StatusCode);

        store.Verify(
            value => value.GetReadingsAsync(
                "METER001",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Readings_MeterRequestsDifferentMeter_ReturnsForbidden()
    {
        // Arrange
        Mock<IReadingStore> store = new();
        Mock<IBillingService> billing = new();

        MetersController controller = CreateController(
            store.Object,
            billing.Object,
            CreateUser("METER001", "meter"));

        // Act
        ObjectResult result = await controller.Readings(
            "METER002",
            CancellationToken.None);

        // Assert
        AssertForbidden(result);

        store.Verify(
            value => value.GetReadingsAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Readings_AdminRequestsAnyMeter_ReturnsReadings()
    {
        // Arrange
        IReadOnlyList<Reading> expectedReadings =
            new List<Reading>
            {
                CreateReading("METER002", 0.50m),
            };

        Mock<IReadingStore> store = new();

        store
            .Setup(value => value.GetReadingsAsync(
                "METER002",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedReadings);

        Mock<IBillingService> billing = new();

        MetersController controller = CreateController(
            store.Object,
            billing.Object,
            CreateUser("admin", "admin"));

        // Act
        ObjectResult result = await controller.Readings(
            "METER002",
            CancellationToken.None);

        // Assert
        Assert.Same(expectedReadings, result.Value);

        store.Verify(
            value => value.GetReadingsAsync(
                "METER002",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Bill_MeterRequestsOwnBill_ReturnsBill()
    {
        // Arrange
        Bill expectedBill = new()
        {
            MeterId = "METER001",
            Units = 12.5m,
            UnitPrice = 0.24m,
            Total = 3.00m,
            CalculatedAt = DateTimeOffset.UtcNow,
        };

        Mock<IReadingStore> store = new();
        Mock<IBillingService> billing = new();

        billing
            .Setup(value => value.CalculateAsync(
                "METER001",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedBill);

        MetersController controller = CreateController(
            store.Object,
            billing.Object,
            CreateUser("METER001", "meter"));

        // Act
        ObjectResult result = await controller.Bill(
            "METER001",
            CancellationToken.None);

        // Assert
        Assert.Same(expectedBill, result.Value);

        billing.Verify(
            value => value.CalculateAsync(
                "METER001",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Bill_MeterRequestsDifferentMeter_ReturnsForbidden()
    {
        // Arrange
        Mock<IReadingStore> store = new();
        Mock<IBillingService> billing = new();

        MetersController controller = CreateController(
            store.Object,
            billing.Object,
            CreateUser("METER001", "meter"));

        // Act
        ObjectResult result = await controller.Bill(
            "METER002",
            CancellationToken.None);

        // Assert
        AssertForbidden(result);

        billing.Verify(
            value => value.CalculateAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Readings_MissingIdentity_ReturnsForbidden()
    {
        // Arrange
        Mock<IReadingStore> store = new();
        Mock<IBillingService> billing = new();

        MetersController controller = CreateController(
            store.Object,
            billing.Object,
            new ClaimsPrincipal());

        // Act
        ObjectResult result = await controller.Readings(
            "METER001",
            CancellationToken.None);

        // Assert
        AssertForbidden(result);

        store.Verify(
            value => value.GetReadingsAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Readings_UserWithoutMeterOrAdminRole_ReturnsForbidden()
    {
        // Arrange
        Mock<IReadingStore> store = new();
        Mock<IBillingService> billing = new();

        MetersController controller = CreateController(
            store.Object,
            billing.Object,
            CreateUser("METER001", "viewer"));

        // Act
        ObjectResult result = await controller.Readings(
            "METER001",
            CancellationToken.None);

        // Assert
        AssertForbidden(result);

        store.Verify(
            value => value.GetReadingsAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Bill_ForwardsCancellationTokenToBillingService()
    {
        // Arrange
        using CancellationTokenSource source = new();
        CancellationToken cancellationToken = source.Token;

        Bill expectedBill = new()
        {
            MeterId = "METER001",
            Units = 1m,
            UnitPrice = 0.24m,
            Total = 0.24m,
            CalculatedAt = DateTimeOffset.UtcNow,
        };

        Mock<IReadingStore> store = new();
        Mock<IBillingService> billing = new();

        billing
            .Setup(value => value.CalculateAsync(
                "METER001",
                cancellationToken))
            .ReturnsAsync(expectedBill);

        MetersController controller = CreateController(
            store.Object,
            billing.Object,
            CreateUser("METER001", "meter"));

        // Act
        await controller.Bill(
            "METER001",
            cancellationToken);

        // Assert
        billing.Verify(
            value => value.CalculateAsync(
                "METER001",
                cancellationToken),
            Times.Once);
    }

    private static MetersController CreateController(
        IReadingStore store,
        IBillingService billing,
        ClaimsPrincipal user)
    {
        MetersController controller = new(store, billing);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = user,
            },
        };

        return controller;
    }

    private static ClaimsPrincipal CreateUser(
        string name,
        string role)
    {
        Claim[] claims =
        {
            new(ClaimTypes.Name, name),
            new(ClaimTypes.Role, role),
        };

        ClaimsIdentity identity = new(
            claims,
            authenticationType: "TestAuthentication");

        return new ClaimsPrincipal(identity);
    }

    private static Reading CreateReading(
        string meterId,
        decimal kilowattHours)
    {
        return new Reading
        {
            MeterId = meterId,
            KilowattHours = kilowattHours,
            Timestamp = DateTimeOffset.UtcNow,
        };
    }

    private static void AssertForbidden(
        ObjectResult result)
    {
        Assert.Equal(403, result.StatusCode);

        ApiResponse<ApiError> response =
            Assert.IsType<ApiResponse<ApiError>>(result.Value);

        Assert.False(response.Ok);
        Assert.Equal(403, response.Status);
        Assert.Equal(
            ApiErrorCode.Forbidden,
            response.Response.Error);

        Assert.Equal(
            "not allowed",
            response.Response.Message);
    }
}