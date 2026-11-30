using System.Reflection;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Moq;

using SmartMeter.Model;
using SmartMeter.Server.Controllers;
using SmartMeter.Server.Models;
using SmartMeter.Server.Services;

using Xunit;

namespace SmartMeter.Server.Tests.Controllers;

public sealed class GridControllerTests
{
    [Fact]
    public async Task List_AlertsExist_ReturnsAlerts()
    {
        // Arrange
        IReadOnlyList<GridAlert> expectedAlerts =
            new List<GridAlert>
            {
                CreateAlert("High electricity demand"),
                CreateAlert("Grid maintenance"),
            };

        Mock<IGridAlertService> alertService = new();

        alertService
            .Setup(value => value.GetAlertsAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedAlerts);

        GridController controller =
            new(alertService.Object);

        // Act
        ObjectResult result = await controller.List(
            CancellationToken.None);

        // Assert
        Assert.Same(expectedAlerts, result.Value);
        Assert.Null(result.StatusCode);

        alertService.Verify(
            value => value.GetAlertsAsync(
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task List_NoAlerts_ReturnsEmptyCollection()
    {
        // Arrange
        IReadOnlyList<GridAlert> expectedAlerts =
            Array.Empty<GridAlert>();

        Mock<IGridAlertService> alertService = new();

        alertService
            .Setup(value => value.GetAlertsAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedAlerts);

        GridController controller =
            new(alertService.Object);

        // Act
        ObjectResult result = await controller.List(
            CancellationToken.None);

        // Assert
        IReadOnlyList<GridAlert> alerts =
            Assert.IsAssignableFrom<IReadOnlyList<GridAlert>>(
                result.Value);

        Assert.Empty(alerts);
    }

    [Fact]
    public async Task List_ForwardsCancellationToken()
    {
        // Arrange
        using CancellationTokenSource source = new();
        CancellationToken cancellationToken = source.Token;

        Mock<IGridAlertService> alertService = new();

        alertService
            .Setup(value => value.GetAlertsAsync(
                cancellationToken))
            .ReturnsAsync(Array.Empty<GridAlert>());

        GridController controller =
            new(alertService.Object);

        // Act
        await controller.List(cancellationToken);

        // Assert
        alertService.Verify(
            value => value.GetAlertsAsync(
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public async Task Raise_ValidRequest_ReturnsRaisedAlert()
    {
        // Arrange
        RaiseAlertRequest request = new()
        {
            Message = "Reduce electricity usage",
        };

        GridAlert expectedAlert =
            CreateAlert(request.Message);

        Mock<IGridAlertService> alertService = new();

        alertService
            .Setup(value => value.RaiseAsync(
                request.Message,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedAlert);

        GridController controller =
            new(alertService.Object);

        // Act
        ObjectResult result = await controller.Raise(
            request,
            CancellationToken.None);

        // Assert
        Assert.Same(expectedAlert, result.Value);
        Assert.Null(result.StatusCode);

        alertService.Verify(
            value => value.RaiseAsync(
                "Reduce electricity usage",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Raise_ForwardsCancellationToken()
    {
        // Arrange
        using CancellationTokenSource source = new();
        CancellationToken cancellationToken = source.Token;

        RaiseAlertRequest request = new()
        {
            Message = "Grid warning",
        };

        GridAlert expectedAlert =
            CreateAlert(request.Message);

        Mock<IGridAlertService> alertService = new();

        alertService
            .Setup(value => value.RaiseAsync(
                request.Message,
                cancellationToken))
            .ReturnsAsync(expectedAlert);

        GridController controller =
            new(alertService.Object);

        // Act
        await controller.Raise(
            request,
            cancellationToken);

        // Assert
        alertService.Verify(
            value => value.RaiseAsync(
                request.Message,
                cancellationToken),
            Times.Once);
    }

    [Fact]
    public void GridController_RequiresAuthenticatedUser()
    {
        // Arrange and act
        AuthorizeAttribute? attribute =
            typeof(GridController)
                .GetCustomAttribute<AuthorizeAttribute>();

        // Assert
        Assert.NotNull(attribute);
    }

    [Fact]
    public void Raise_RequiresAdminRole()
    {
        // Arrange
        MethodInfo? method = typeof(GridController)
            .GetMethod(nameof(GridController.Raise));

        Assert.NotNull(method);

        // Act
        AuthorizeAttribute? attribute =
            method.GetCustomAttribute<AuthorizeAttribute>();

        // Assert
        Assert.NotNull(attribute);
        Assert.Equal("admin", attribute.Roles);
    }

    [Fact]
    public void List_DoesNotRequireAdminRole()
    {
        // Arrange
        MethodInfo? method = typeof(GridController)
            .GetMethod(nameof(GridController.List));

        Assert.NotNull(method);

        // Act
        AuthorizeAttribute? attribute =
            method.GetCustomAttribute<AuthorizeAttribute>();

        // Assert
        Assert.Null(attribute);
    }

    private static GridAlert CreateAlert(string message)
    {
        return new GridAlert
        {
            Message = message,
            RaisedAt = DateTimeOffset.UtcNow,
        };
    }
}