using System.Security.Claims;

using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

using Moq;

using SmartMeter.Model;
using SmartMeter.Server.Hubs;
using SmartMeter.Server.Services;
using SmartMeter.Server.Storage;

using Xunit;

namespace SmartMeter.Server.Tests.Hubs;

public sealed class MeterHubTests
{
    [Fact]
    public async Task OnConnectedAsync_AddsMeterConnectionToItsOwnGroup()
    {
        // Arrange
        HubTestContext test = CreateHub();

        // Act
        await test.Hub.OnConnectedAsync();

        // Assert
        test.Groups.Verify(
            value => value.AddToGroupAsync(
                "connection-001",
                "METER001",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task OnConnectedAsync_LoadsReadingsForAuthenticatedMeter()
    {
        // Arrange
        IReadOnlyList<Reading> storedReadings =
            new List<Reading>
            {
                CreateReading("METER001", 0.25m),
                CreateReading("METER001", 0.50m),
            };

        HubTestContext test = CreateHub();

        test.Store
            .Setup(value => value.GetReadingsAsync(
                "METER001",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(storedReadings);

        // Act
        await test.Hub.OnConnectedAsync();

        // Assert
        test.Store.Verify(
            value => value.GetReadingsAsync(
                "METER001",
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task OnConnectedAsync_SendsStoredReadingsToCaller()
    {
        // Arrange
        IReadOnlyList<Reading> storedReadings =
            new List<Reading>
            {
                CreateReading("METER001", 0.25m),
            };

        HubTestContext test = CreateHub();

        test.Store
            .Setup(value => value.GetReadingsAsync(
                "METER001",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(storedReadings);

        // Act
        await test.Hub.OnConnectedAsync();

        // Assert
        test.Caller.Verify(
            value => value.SendCoreAsync(
                "ReadingsLoaded",
                It.Is<object?[]>(arguments =>
                    arguments.Length == 1 &&
                    ReferenceEquals(
                        arguments[0],
                        storedReadings)),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task SubmitReading_InvalidReading_SendsRejectionToCaller()
    {
        // Arrange
        HubTestContext test = CreateHub();

        Reading submittedReading =
            CreateReading("DIFFERENT-METER", -1m);

        test.Verification
            .Setup(value => value.Verify(
                It.Is<Reading>(reading =>
                    reading.MeterId == "METER001")))
            .Returns(VerificationResult.Reject(
                "reading cannot be negative"));

        // Act
        await test.Hub.SubmitReading(submittedReading);

        // Assert
        test.Caller.Verify(
            value => value.SendCoreAsync(
                "ReadingRejected",
                It.Is<object?[]>(arguments =>
                    arguments.Length == 1 &&
                    Equals(
                        arguments[0],
                        "reading cannot be negative")),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task SubmitReading_InvalidReading_DoesNotSaveOrCalculateBill()
    {
        // Arrange
        HubTestContext test = CreateHub();

        Reading submittedReading =
            CreateReading("METER999", -1m);

        test.Verification
            .Setup(value => value.Verify(
                It.IsAny<Reading>()))
            .Returns(VerificationResult.Reject(
                "reading cannot be negative"));

        // Act
        await test.Hub.SubmitReading(submittedReading);

        // Assert
        test.Store.Verify(
            value => value.SaveAsync(
                It.IsAny<Reading>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        test.Billing.Verify(
            value => value.CalculateAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()),
            Times.Never);

        test.BillNotifier.Verify(
            value => value.NotifyMeterAsync(
                It.IsAny<string>(),
                It.IsAny<Bill>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task SubmitReading_ValidReading_UsesAuthenticatedMeterId()
    {
        // Arrange
        HubTestContext test = CreateHub();

        Reading submittedReading =
            CreateReading("METER999", 0.25m);

        Reading? verifiedReading = null;

        test.Verification
            .Setup(value => value.Verify(
                It.IsAny<Reading>()))
            .Callback<Reading>(reading =>
                verifiedReading = reading)
            .Returns(VerificationResult.Accept());

        Bill bill = CreateBill("METER001");

        test.Billing
            .Setup(value => value.CalculateAsync(
                "METER001",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(bill);

        // Act
        await test.Hub.SubmitReading(submittedReading);

        // Assert
        Assert.NotNull(verifiedReading);
        Assert.Equal(
            "METER001",
            verifiedReading.MeterId);

        Assert.Equal(
            submittedReading.KilowattHours,
            verifiedReading.KilowattHours);

        Assert.Equal(
            submittedReading.Timestamp,
            verifiedReading.Timestamp);
    }

    [Fact]
    public async Task SubmitReading_ValidReading_SavesStampedReading()
    {
        // Arrange
        HubTestContext test = CreateHub();

        Reading submittedReading =
            CreateReading("METER999", 0.25m);

        test.Verification
            .Setup(value => value.Verify(
                It.IsAny<Reading>()))
            .Returns(VerificationResult.Accept());

        Bill bill = CreateBill("METER001");

        test.Billing
            .Setup(value => value.CalculateAsync(
                "METER001",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(bill);

        // Act
        await test.Hub.SubmitReading(submittedReading);

        // Assert
        test.Store.Verify(
            value => value.SaveAsync(
                It.Is<Reading>(reading =>
                    reading.MeterId == "METER001" &&
                    reading.KilowattHours == 0.25m),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task SubmitReading_ValidReading_CalculatesBillAfterSaving()
    {
        // Arrange
        HubTestContext test = CreateHub();
        List<string> callOrder = new();

        Reading submittedReading =
            CreateReading("METER999", 0.25m);

        test.Verification
            .Setup(value => value.Verify(
                It.IsAny<Reading>()))
            .Returns(VerificationResult.Accept());

        test.Store
            .Setup(value => value.SaveAsync(
                It.IsAny<Reading>(),
                It.IsAny<CancellationToken>()))
            .Callback(() =>
                callOrder.Add("save"))
            .Returns(Task.CompletedTask);

        Bill bill = CreateBill("METER001");

        test.Billing
            .Setup(value => value.CalculateAsync(
                "METER001",
                It.IsAny<CancellationToken>()))
            .Callback(() =>
                callOrder.Add("bill"))
            .ReturnsAsync(bill);

        // Act
        await test.Hub.SubmitReading(submittedReading);

        // Assert
        Assert.Equal(
            new[] { "save", "bill" },
            callOrder);
    }

    [Fact]
    public async Task SubmitReading_ValidReading_NotifiesAuthenticatedMeter()
    {
        // Arrange
        HubTestContext test = CreateHub();

        Reading submittedReading =
            CreateReading("METER999", 0.25m);

        test.Verification
            .Setup(value => value.Verify(
                It.IsAny<Reading>()))
            .Returns(VerificationResult.Accept());

        Bill expectedBill = CreateBill("METER001");

        test.Billing
            .Setup(value => value.CalculateAsync(
                "METER001",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedBill);

        // Act
        await test.Hub.SubmitReading(submittedReading);

        // Assert
        test.BillNotifier.Verify(
            value => value.NotifyMeterAsync(
                "METER001",
                expectedBill,
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    private static HubTestContext CreateHub()
    {
        Mock<IReadingStore> store = new();

        store
            .Setup(value => value.GetReadingsAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Reading>());

        store
            .Setup(value => value.SaveAsync(
                It.IsAny<Reading>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        Mock<IVerificationService> verification = new();
        Mock<IBillingService> billing = new();
        Mock<IBillNotifier> billNotifier = new();
        Mock<ILogger<MeterHub>> logger = new();

        Mock<HubCallerContext> hubContext = new();

        hubContext
            .SetupGet(value => value.ConnectionId)
            .Returns("connection-001");

        hubContext
            .SetupGet(value => value.User)
            .Returns(CreateUser("METER001"));

        // Clients.Caller returns ISingleClientProxy in .NET 10.
        Mock<ISingleClientProxy> caller = new();

        caller
            .Setup(value => value.SendCoreAsync(
                It.IsAny<string>(),
                It.IsAny<object?[]>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        Mock<IHubCallerClients> clients = new();

        clients
            .SetupGet(value => value.Caller)
            .Returns(caller.Object);

        Mock<IGroupManager> groups = new();

        groups
            .Setup(value => value.AddToGroupAsync(
                It.IsAny<string>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        MeterHub hub = new(
            store.Object,
            verification.Object,
            billing.Object,
            billNotifier.Object,
            logger.Object)
        {
            Context = hubContext.Object,
            Clients = clients.Object,
            Groups = groups.Object,
        };

        return new HubTestContext(
            hub,
            store,
            verification,
            billing,
            billNotifier,
            caller,
            groups);
    }

    private static ClaimsPrincipal CreateUser(
        string meterId)
    {
        Claim[] claims =
        {
            new(ClaimTypes.Name, meterId),
            new(ClaimTypes.Role, "meter"),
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

    private static Bill CreateBill(string meterId)
    {
        return new Bill
        {
            MeterId = meterId,
            Units = 0.25m,
            UnitPrice = 0.24m,
            Total = 0.06m,
            CalculatedAt = DateTimeOffset.UtcNow,
        };
    }

    private sealed record HubTestContext(
        MeterHub Hub,
        Mock<IReadingStore> Store,
        Mock<IVerificationService> Verification,
        Mock<IBillingService> Billing,
        Mock<IBillNotifier> BillNotifier,
        Mock<ISingleClientProxy> Caller,
        Mock<IGroupManager> Groups);
}