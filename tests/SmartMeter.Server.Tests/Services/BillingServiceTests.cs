using Microsoft.Extensions.Configuration;
using Moq;
using SmartMeter.Model;
using SmartMeter.Server.Services;
using SmartMeter.Server.Storage;
using Xunit;

namespace SmartMeter.Server.Tests.Services;

public sealed class BillingServiceTests
{
    [Fact]
    public async Task CalculateAsync_UsesReadingsFromStore()
    {
        // Arrange
        IReadOnlyList<Reading> storedReadings = new List<Reading>
        {
            CreateReading("METER001", 5m),
            CreateReading("METER001", 7.5m),
        };

        Mock<IReadingStore> store = new();

        store
            .Setup(value => value.GetReadingsAsync(
                "METER001",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(storedReadings);

        IConfiguration configuration = CreateConfiguration("0.24");

        BillingService service = new(
            store.Object,
            configuration,
            new FlatRateBillCalculationStrategy());

        // Act
        Bill bill = await service.CalculateAsync("METER001");

        // Assert
        Assert.Equal(12.5m, bill.Units);
        Assert.Equal(0.24m, bill.UnitPrice);
        Assert.Equal(3.00m, bill.Total);

        store.Verify(
            value => value.GetReadingsAsync(
                "METER001",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CalculateAsync_UsesConfiguredUnitPrice()
    {
        // Arrange
        Mock<IReadingStore> store = CreateStore(
            "METER001",
            new List<Reading>
            {
                CreateReading("METER001", 10m),
            });

        BillingService service = new(
            store.Object,
            CreateConfiguration("0.30"),
            new FlatRateBillCalculationStrategy());

        // Act
        Bill bill = await service.CalculateAsync("METER001");

        // Assert
        Assert.Equal(0.30m, bill.UnitPrice);
        Assert.Equal(3.00m, bill.Total);
    }

    [Fact]
    public async Task CalculateAsync_ForwardsMeterIdToCalculationStrategy()
    {
        // Arrange
        IReadOnlyList<Reading> readings = new List<Reading>
        {
            CreateReading("METER002", 1m),
        };

        Mock<IReadingStore> store = CreateStore("METER002", readings);
        Mock<IBillCalculationStrategy> strategy = new();

        Bill expectedBill = new()
        {
            MeterId = "METER002",
            Units = 1m,
            UnitPrice = 0.24m,
            Total = 0.24m,
            CalculatedAt = DateTimeOffset.UtcNow,
        };

        strategy
            .Setup(value => value.Calculate(
                "METER002",
                readings,
                0.24m))
            .Returns(expectedBill);

        BillingService service = new(
            store.Object,
            CreateConfiguration("0.24"),
            strategy.Object);

        // Act
        Bill actualBill = await service.CalculateAsync("METER002");

        // Assert
        Assert.Same(expectedBill, actualBill);

        strategy.Verify(
            value => value.Calculate(
                "METER002",
                readings,
                0.24m),
            Times.Once);
    }

    [Fact]
    public async Task CalculateAsync_ForwardsCancellationTokenToStore()
    {
        // Arrange
        using CancellationTokenSource source = new();
        CancellationToken cancellationToken = source.Token;

        Mock<IReadingStore> store = new();

        store
            .Setup(value => value.GetReadingsAsync(
                "METER001",
                cancellationToken))
            .ReturnsAsync(Array.Empty<Reading>());

        BillingService service = new(
            store.Object,
            CreateConfiguration("0.24"),
            new FlatRateBillCalculationStrategy());

        // Act
        await service.CalculateAsync("METER001", cancellationToken);

        // Assert
        store.Verify(
            value => value.GetReadingsAsync(
                "METER001",
                cancellationToken),
            Times.Once);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-number")]
    [InlineData("-0.01")]
    public async Task CalculateAsync_InvalidUnitPrice_ThrowsException(
        string? configuredPrice)
    {
        // Arrange
        Mock<IReadingStore> store = CreateStore(
            "METER001",
            Array.Empty<Reading>());

        BillingService service = new(
            store.Object,
            CreateConfiguration(configuredPrice),
            new FlatRateBillCalculationStrategy());

        // Act
        InvalidOperationException exception =
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.CalculateAsync("METER001"));

        // Assert
        Assert.Equal(
            "Billing:UnitPricePerKwh must be a valid non-negative decimal value.",
            exception.Message);
    }

    [Fact]
    public async Task CalculateAsync_ZeroUnitPrice_IsAllowed()
    {
        // Arrange
        Mock<IReadingStore> store = CreateStore(
            "METER001",
            new List<Reading>
            {
                CreateReading("METER001", 10m),
            });

        BillingService service = new(
            store.Object,
            CreateConfiguration("0"),
            new FlatRateBillCalculationStrategy());

        // Act
        Bill bill = await service.CalculateAsync("METER001");

        // Assert
        Assert.Equal(0m, bill.UnitPrice);
        Assert.Equal(0m, bill.Total);
    }

    private static Mock<IReadingStore> CreateStore(
        string meterId,
        IReadOnlyList<Reading> readings)
    {
        Mock<IReadingStore> store = new();

        store
            .Setup(value => value.GetReadingsAsync(
                meterId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(readings);

        return store;
    }

    private static IConfiguration CreateConfiguration(string? unitPrice)
    {
        Dictionary<string, string?> settings = new()
        {
            ["Billing:UnitPricePerKwh"] = unitPrice,
        };

        return new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();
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
}