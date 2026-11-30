using Moq;

using SmartMeter.Model;
using SmartMeter.Server.Services;

using Xunit;

namespace SmartMeter.Server.Tests.Services;

public sealed class GridAlertServiceTests
{
    [Fact]
    public async Task RaiseAsync_ValidMessage_ReturnsAlert()
    {
        // Arrange
        Mock<IAlertNotifier> notifier = new();
        GridAlertService service = new(notifier.Object);

        DateTimeOffset beforeRaise = DateTimeOffset.UtcNow;

        // Act
        GridAlert alert = await service.RaiseAsync(
            "High electricity demand");

        DateTimeOffset afterRaise = DateTimeOffset.UtcNow;

        // Assert
        Assert.Equal("High electricity demand", alert.Message);
        Assert.InRange(alert.RaisedAt, beforeRaise, afterRaise);
    }

    [Fact]
    public async Task RaiseAsync_ValidMessage_StoresAlert()
    {
        // Arrange
        Mock<IAlertNotifier> notifier = new();
        GridAlertService service = new(notifier.Object);

        // Act
        GridAlert raisedAlert = await service.RaiseAsync(
            "Grid maintenance in progress");

        IReadOnlyList<GridAlert> storedAlerts =
            await service.GetAlertsAsync();

        // Assert
        GridAlert storedAlert = Assert.Single(storedAlerts);
        Assert.Equal(raisedAlert, storedAlert);
    }

    [Fact]
    public async Task RaiseAsync_ValidAlert_NotifiesAllClientsOnce()
    {
        // Arrange
        Mock<IAlertNotifier> notifier = new();
        GridAlertService service = new(notifier.Object);

        // Act
        GridAlert alert = await service.RaiseAsync(
            "Reduce electricity usage");

        // Assert
        notifier.Verify(
            value => value.NotifyAllAsync(
                alert,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RaiseAsync_ForwardsCancellationToken()
    {
        // Arrange
        using CancellationTokenSource source = new();
        CancellationToken cancellationToken = source.Token;

        Mock<IAlertNotifier> notifier = new();
        GridAlertService service = new(notifier.Object);

        // Act
        GridAlert alert = await service.RaiseAsync(
            "Grid warning",
            cancellationToken);

        // Assert
        notifier.Verify(
            value => value.NotifyAllAsync(
                alert,
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task GetAlertsAsync_NoAlerts_ReturnsEmptyCollection()
    {
        // Arrange
        Mock<IAlertNotifier> notifier = new();
        GridAlertService service = new(notifier.Object);

        // Act
        IReadOnlyList<GridAlert> alerts =
            await service.GetAlertsAsync();

        // Assert
        Assert.Empty(alerts);
    }

    [Fact]
    public async Task GetAlertsAsync_MultipleAlerts_ReturnsOldestFirst()
    {
        // Arrange
        Mock<IAlertNotifier> notifier = new();
        GridAlertService service = new(notifier.Object);

        // Act
        GridAlert first = await service.RaiseAsync(
            "First warning");

        GridAlert second = await service.RaiseAsync(
            "Second warning");

        GridAlert third = await service.RaiseAsync(
            "Third warning");

        IReadOnlyList<GridAlert> alerts =
            await service.GetAlertsAsync();

        // Assert
        Assert.Equal(3, alerts.Count);
        Assert.Equal(first, alerts[0]);
        Assert.Equal(second, alerts[1]);
        Assert.Equal(third, alerts[2]);
    }

    [Fact]
    public async Task GetAlertsAsync_ChangingReturnedList_DoesNotChangeStoredAlerts()
    {
        // Arrange
        Mock<IAlertNotifier> notifier = new();
        GridAlertService service = new(notifier.Object);

        await service.RaiseAsync("Original warning");

        IReadOnlyList<GridAlert> firstResult =
            await service.GetAlertsAsync();

        // Act
        List<GridAlert> localCopy = firstResult.ToList();

        localCopy.Add(new GridAlert
        {
            Message = "Local change",
            RaisedAt = DateTimeOffset.UtcNow,
        });

        IReadOnlyList<GridAlert> secondResult =
            await service.GetAlertsAsync();

        // Assert
        Assert.Single(secondResult);
        Assert.Equal(
            "Original warning",
            secondResult[0].Message);
    }

    [Fact]
    public async Task RaiseAsync_ConcurrentAlerts_PreservesAllAlerts()
    {
        // Arrange
        Mock<IAlertNotifier> notifier = new();
        GridAlertService service = new(notifier.Object);

        const int alertCount = 50;

        Task<GridAlert>[] tasks = Enumerable
            .Range(1, alertCount)
            .Select(index => service.RaiseAsync(
                $"Grid alert {index}"))
            .ToArray();

        // Act
        await Task.WhenAll(tasks);

        IReadOnlyList<GridAlert> alerts =
            await service.GetAlertsAsync();

        // Assert
        Assert.Equal(alertCount, alerts.Count);

        notifier.Verify(
            value => value.NotifyAllAsync(
                It.IsAny<GridAlert>(),
                It.IsAny<CancellationToken>()),
            Times.Exactly(alertCount));
    }

    [Fact]
    public async Task RaiseAsync_NotifierFails_AlertRemainsStored()
    {
        // Arrange
        Mock<IAlertNotifier> notifier = new();

        notifier
            .Setup(value => value.NotifyAllAsync(
                It.IsAny<GridAlert>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException(
                "Notification unavailable"));

        GridAlertService service = new(notifier.Object);

        // Act
        IOException exception =
            await Assert.ThrowsAsync<IOException>(
                () => service.RaiseAsync(
                    "Grid warning"));

        IReadOnlyList<GridAlert> alerts =
            await service.GetAlertsAsync();

        // Assert
        Assert.Equal(
            "Notification unavailable",
            exception.Message);

        GridAlert storedAlert = Assert.Single(alerts);
        Assert.Equal("Grid warning", storedAlert.Message);
    }
}