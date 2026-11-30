using SmartMeter.Model;
using SmartMeter.Server.Services;
using Xunit;

namespace SmartMeter.Server.Tests.Services;

public sealed class FlatRateBillCalculationStrategyTests
{
    private readonly FlatRateBillCalculationStrategy _strategy = new();

    [Fact]
    public void Calculate_MultipleReadings_CalculatesExpectedBill()
    {
        // Arrange
        IReadOnlyList<Reading> readings = new List<Reading>
        {
            CreateReading(5.5m),
            CreateReading(7.0m),
        };

        // Act
        Bill bill = _strategy.Calculate(
            meterId: "METER001",
            readings: readings,
            unitPrice: 0.24m);

        // Assert
        Assert.Equal("METER001", bill.MeterId);
        Assert.Equal(12.5m, bill.Units);
        Assert.Equal(0.24m, bill.UnitPrice);
        Assert.Equal(3.00m, bill.Total);
    }

    [Fact]
    public void Calculate_NoReadings_ReturnsZeroBill()
    {
        // Act
        Bill bill = _strategy.Calculate(
            meterId: "METER001",
            readings: Array.Empty<Reading>(),
            unitPrice: 0.24m);

        // Assert
        Assert.Equal("METER001", bill.MeterId);
        Assert.Equal(0m, bill.Units);
        Assert.Equal(0.24m, bill.UnitPrice);
        Assert.Equal(0m, bill.Total);
    }

    [Fact]
    public void Calculate_TotalWithMoreThanTwoDecimalPlaces_RoundsToTwoPlaces()
    {
        // Arrange
        IReadOnlyList<Reading> readings = new List<Reading>
        {
            CreateReading(1.234m),
        };

        // Act
        Bill bill = _strategy.Calculate(
            meterId: "METER001",
            readings: readings,
            unitPrice: 0.24m);

        // Assert
        // 1.234 × £0.24 = £0.29616, which rounds to £0.30.
        Assert.Equal(0.30m, bill.Total);
    }

    [Fact]
    public void Calculate_PreservesUnroundedUnitTotal()
    {
        // Arrange
        IReadOnlyList<Reading> readings = new List<Reading>
        {
            CreateReading(1.111m),
            CreateReading(2.222m),
        };

        // Act
        Bill bill = _strategy.Calculate(
            meterId: "METER001",
            readings: readings,
            unitPrice: 0.24m);

        // Assert
        Assert.Equal(3.333m, bill.Units);
    }

    [Fact]
    public void Calculate_SetsCalculationTimestamp()
    {
        // Arrange
        DateTimeOffset beforeCalculation = DateTimeOffset.UtcNow;

        // Act
        Bill bill = _strategy.Calculate(
            meterId: "METER001",
            readings: Array.Empty<Reading>(),
            unitPrice: 0.24m);

        DateTimeOffset afterCalculation = DateTimeOffset.UtcNow;

        // Assert
        Assert.InRange(
            bill.CalculatedAt,
            beforeCalculation,
            afterCalculation);
    }

    [Theory]
    [InlineData(1, 0.24, 0.24)]
    [InlineData(10, 0.24, 2.40)]
    [InlineData(12.5, 0.24, 3.00)]
    [InlineData(100, 0.24, 24.00)]
    public void Calculate_DifferentConsumptionValues_ReturnsExpectedTotal(
        double units,
        double unitPrice,
        double expectedTotal)
    {
        // Arrange
        IReadOnlyList<Reading> readings = new List<Reading>
        {
            CreateReading((decimal)units),
        };

        // Act
        Bill bill = _strategy.Calculate(
            meterId: "METER001",
            readings: readings,
            unitPrice: (decimal)unitPrice);

        // Assert
        Assert.Equal((decimal)expectedTotal, bill.Total);
    }

    private static Reading CreateReading(decimal kilowattHours)
    {
        return new Reading
        {
            MeterId = "METER001",
            KilowattHours = kilowattHours,
            Timestamp = DateTimeOffset.UtcNow,
        };
    }
}