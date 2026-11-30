using SmartMeter.Model;
using SmartMeter.Server.Services;
using Xunit;

namespace SmartMeter.Server.Tests.Services;

public sealed class VerificationServiceTests
{
    private readonly VerificationService _service = new();

    [Fact]
    public void Verify_ValidReading_AcceptsReading()
    {
        // Arrange
        Reading reading = CreateReading(
            meterId: "METER001",
            kilowattHours: 0.25m,
            timestamp: DateTimeOffset.UtcNow);

        // Act
        VerificationResult result = _service.Verify(reading);

        // Assert
        Assert.True(result.IsAccepted);
        Assert.Equal(string.Empty, result.Reason);
    }

    [Fact]
    public void Verify_EmptyMeterId_RejectsReading()
    {
        Reading reading = CreateReading(
            meterId: string.Empty,
            kilowattHours: 0.25m,
            timestamp: DateTimeOffset.UtcNow);

        VerificationResult result = _service.Verify(reading);

        Assert.False(result.IsAccepted);
        Assert.Equal("meter id is missing", result.Reason);
    }

    [Fact]
    public void Verify_WhitespaceMeterId_RejectsReading()
    {
        Reading reading = CreateReading(
            meterId: "   ",
            kilowattHours: 0.25m,
            timestamp: DateTimeOffset.UtcNow);

        VerificationResult result = _service.Verify(reading);

        Assert.False(result.IsAccepted);
        Assert.Equal("meter id is missing", result.Reason);
    }

    [Fact]
    public void Verify_NegativeReading_RejectsReading()
    {
        Reading reading = CreateReading(
            meterId: "METER001",
            kilowattHours: -0.01m,
            timestamp: DateTimeOffset.UtcNow);

        VerificationResult result = _service.Verify(reading);

        Assert.False(result.IsAccepted);
        Assert.Equal("reading cannot be negative", result.Reason);
    }

    [Fact]
    public void Verify_ZeroReading_AcceptsReading()
    {
        Reading reading = CreateReading(
            meterId: "METER001",
            kilowattHours: 0m,
            timestamp: DateTimeOffset.UtcNow);

        VerificationResult result = _service.Verify(reading);

        Assert.True(result.IsAccepted);
    }

    [Fact]
    public void Verify_ExactlyMaximumReading_AcceptsReading()
    {
        Reading reading = CreateReading(
            meterId: "METER001",
            kilowattHours: 100m,
            timestamp: DateTimeOffset.UtcNow);

        VerificationResult result = _service.Verify(reading);

        Assert.True(result.IsAccepted);
    }

    [Fact]
    public void Verify_AboveMaximumReading_RejectsReading()
    {
        Reading reading = CreateReading(
            meterId: "METER001",
            kilowattHours: 100.01m,
            timestamp: DateTimeOffset.UtcNow);

        VerificationResult result = _service.Verify(reading);

        Assert.False(result.IsAccepted);
        Assert.Equal(
            "reading is larger than a meter could send in one interval",
            result.Reason);
    }

    [Fact]
    public void Verify_TimestampWithinTolerance_AcceptsReading()
    {
        Reading reading = CreateReading(
            meterId: "METER001",
            kilowattHours: 0.25m,
            timestamp: DateTimeOffset.UtcNow.AddMinutes(4));

        VerificationResult result = _service.Verify(reading);

        Assert.True(result.IsAccepted);
    }

    [Fact]
    public void Verify_TimestampBeyondTolerance_RejectsReading()
    {
        Reading reading = CreateReading(
            meterId: "METER001",
            kilowattHours: 0.25m,
            timestamp: DateTimeOffset.UtcNow.AddMinutes(6));

        VerificationResult result = _service.Verify(reading);

        Assert.False(result.IsAccepted);
        Assert.Equal("reading is dated in the future", result.Reason);
    }

    private static Reading CreateReading(
        string meterId,
        decimal kilowattHours,
        DateTimeOffset timestamp)
    {
        return new Reading
        {
            MeterId = meterId,
            KilowattHours = kilowattHours,
            Timestamp = timestamp,
        };
    }
}