using System.Text.Json;
using SmartMeter.Model;
using SmartMeter.Server.Storage;
using Xunit;

namespace SmartMeter.Server.Tests.Storage;

public sealed class JsonReadingStoreTests : IDisposable
{
    private readonly string _testDirectory;
    private readonly string _storagePath;

    public JsonReadingStoreTests()
    {
        // Each test receives its own temporary folder and JSON file.
        // This prevents the tests from changing the application's real data.
        _testDirectory = Path.Combine(
            Path.GetTempPath(),
            "SmartMeterTests",
            Guid.NewGuid().ToString("N"));

        _storagePath = Path.Combine(
            _testDirectory,
            "readings.json");
    }

    [Fact]
    public async Task GetReadingsAsync_FileDoesNotExist_ReturnsEmptyCollection()
    {
        // Arrange
        JsonReadingStore store = new(_storagePath);

        // Act
        IReadOnlyList<Reading> readings =
            await store.GetReadingsAsync("METER001");

        // Assert
        Assert.Empty(readings);
    }

    [Fact]
    public async Task SaveAsync_ValidReading_SavesAndRetrievesReading()
    {
        // Arrange
        JsonReadingStore store = new(_storagePath);

        Reading expectedReading = CreateReading(
            meterId: "METER001",
            kilowattHours: 0.25m,
            timestamp: DateTimeOffset.UtcNow);

        // Act
        await store.SaveAsync(expectedReading);

        IReadOnlyList<Reading> readings =
            await store.GetReadingsAsync("METER001");

        // Assert
        Reading actualReading = Assert.Single(readings);
        Assert.Equal(expectedReading, actualReading);
    }

    [Fact]
    public async Task SaveAsync_CreatesStorageDirectoryAndFile()
    {
        // Arrange
        JsonReadingStore store = new(_storagePath);

        // Act
        await store.SaveAsync(
            CreateReading(
                meterId: "METER001",
                kilowattHours: 0.25m,
                timestamp: DateTimeOffset.UtcNow));

        // Assert
        Assert.True(Directory.Exists(_testDirectory));
        Assert.True(File.Exists(_storagePath));
    }

    [Fact]
    public async Task Constructor_ExistingFile_LoadsStoredReadings()
    {
        // Arrange
        JsonReadingStore firstStore = new(_storagePath);

        Reading expectedReading = CreateReading(
            meterId: "METER001",
            kilowattHours: 0.25m,
            timestamp: DateTimeOffset.UtcNow);

        await firstStore.SaveAsync(expectedReading);

        // Act
        // Creating another instance simulates restarting the server.
        JsonReadingStore restartedStore = new(_storagePath);

        IReadOnlyList<Reading> readings =
            await restartedStore.GetReadingsAsync("METER001");

        // Assert
        Reading actualReading = Assert.Single(readings);
        Assert.Equal(expectedReading, actualReading);
    }

    [Fact]
    public async Task SaveAsync_DifferentMeters_KeepsReadingsSeparate()
    {
        // Arrange
        JsonReadingStore store = new(_storagePath);

        // Act
        await store.SaveAsync(
            CreateReading(
                "METER001",
                0.25m,
                DateTimeOffset.UtcNow));

        await store.SaveAsync(
            CreateReading(
                "METER002",
                0.50m,
                DateTimeOffset.UtcNow));

        IReadOnlyList<Reading> meterOneReadings =
            await store.GetReadingsAsync("METER001");

        IReadOnlyList<Reading> meterTwoReadings =
            await store.GetReadingsAsync("METER002");

        // Assert
        Reading meterOne = Assert.Single(meterOneReadings);
        Reading meterTwo = Assert.Single(meterTwoReadings);

        Assert.Equal("METER001", meterOne.MeterId);
        Assert.Equal("METER002", meterTwo.MeterId);
    }

    [Fact]
    public async Task GetReadingsAsync_ReturnsReadingsInTimestampOrder()
    {
        // Arrange
        JsonReadingStore store = new(_storagePath);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        Reading laterReading = CreateReading(
            meterId: "METER001",
            kilowattHours: 0.50m,
            timestamp: now.AddMinutes(2));

        Reading earlierReading = CreateReading(
            meterId: "METER001",
            kilowattHours: 0.25m,
            timestamp: now);

        // Save them in the wrong order deliberately.
        await store.SaveAsync(laterReading);
        await store.SaveAsync(earlierReading);

        // Act
        IReadOnlyList<Reading> readings =
            await store.GetReadingsAsync("METER001");

        // Assert
        Assert.Equal(2, readings.Count);
        Assert.Equal(earlierReading.Timestamp, readings[0].Timestamp);
        Assert.Equal(laterReading.Timestamp, readings[1].Timestamp);
    }

    [Fact]
    public async Task GetMeterIdsAsync_ReturnsMeterIdsAlphabetically()
    {
        // Arrange
        JsonReadingStore store = new(_storagePath);

        await store.SaveAsync(
            CreateReading("METER003", 0.25m, DateTimeOffset.UtcNow));

        await store.SaveAsync(
            CreateReading("METER001", 0.25m, DateTimeOffset.UtcNow));

        await store.SaveAsync(
            CreateReading("METER002", 0.25m, DateTimeOffset.UtcNow));

        // Act
        IReadOnlyList<string> meterIds =
            await store.GetMeterIdsAsync();

        // Assert
        Assert.Equal(
            new[] { "METER001", "METER002", "METER003" },
            meterIds);
    }

    [Fact]
    public async Task SaveAsync_MultipleReadings_PreservesExistingReadings()
    {
        // Arrange
        JsonReadingStore store = new(_storagePath);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        // Act
        await store.SaveAsync(
            CreateReading("METER001", 0.10m, now));

        await store.SaveAsync(
            CreateReading("METER001", 0.20m, now.AddSeconds(1)));

        await store.SaveAsync(
            CreateReading("METER001", 0.30m, now.AddSeconds(2)));

        IReadOnlyList<Reading> readings =
            await store.GetReadingsAsync("METER001");

        // Assert
        Assert.Equal(3, readings.Count);
        Assert.Equal(
            0.60m,
            readings.Sum(reading => reading.KilowattHours));
    }

    [Fact]
    public async Task SaveAsync_ConcurrentWrites_PreservesAllReadings()
    {
        // Arrange
        JsonReadingStore store = new(_storagePath);
        const int readingCount = 50;

        Task[] writes = Enumerable
            .Range(1, readingCount)
            .Select(index => store.SaveAsync(
                CreateReading(
                    meterId: $"METER{index % 12 + 1:D3}",
                    kilowattHours: 0.10m,
                    timestamp: DateTimeOffset.UtcNow
                        .AddMilliseconds(index))))
            .ToArray();

        // Act
        await Task.WhenAll(writes);

        IReadOnlyList<string> meterIds =
            await store.GetMeterIdsAsync();

        int savedReadingCount = 0;

        foreach (string meterId in meterIds)
        {
            IReadOnlyList<Reading> readings =
                await store.GetReadingsAsync(meterId);

            savedReadingCount += readings.Count;
        }

        // Assert
        Assert.Equal(readingCount, savedReadingCount);
        Assert.Equal(12, meterIds.Count);
    }

    [Fact]
    public async Task SaveAsync_SuccessfulWrite_RemovesTemporaryFile()
    {
        // Arrange
        JsonReadingStore store = new(_storagePath);

        // Act
        await store.SaveAsync(
            CreateReading(
                "METER001",
                0.25m,
                DateTimeOffset.UtcNow));

        // Assert
        Assert.True(File.Exists(_storagePath));
        Assert.False(File.Exists(_storagePath + ".tmp"));
    }

    [Fact]
    public async Task SaveAsync_ProducesValidJson()
    {
        // Arrange
        JsonReadingStore store = new(_storagePath);

        await store.SaveAsync(
            CreateReading(
                "METER001",
                0.25m,
                DateTimeOffset.UtcNow));

        // Act
        string json = await File.ReadAllTextAsync(_storagePath);

        using JsonDocument document = JsonDocument.Parse(json);

        // Assert
        Assert.Equal(
            JsonValueKind.Object,
            document.RootElement.ValueKind);

        Assert.True(
            document.RootElement.TryGetProperty(
                "METER001",
                out JsonElement meterReadings));

        Assert.Equal(
            JsonValueKind.Array,
            meterReadings.ValueKind);

        Assert.Equal(1, meterReadings.GetArrayLength());
    }

    [Fact]
    public async Task GetReadingsAsync_ChangingReturnedList_DoesNotChangeStore()
    {
        // Arrange
        JsonReadingStore store = new(_storagePath);

        await store.SaveAsync(
            CreateReading(
                "METER001",
                0.25m,
                DateTimeOffset.UtcNow));

        IReadOnlyList<Reading> firstResult =
            await store.GetReadingsAsync("METER001");

        // Act
        List<Reading> localCopy = firstResult.ToList();

        localCopy.Add(
            CreateReading(
                "METER001",
                99m,
                DateTimeOffset.UtcNow));

        IReadOnlyList<Reading> secondResult =
            await store.GetReadingsAsync("METER001");

        // Assert
        Assert.Single(secondResult);
    }

    public void Dispose()
    {
        if (!Directory.Exists(_testDirectory))
        {
            return;
        }

        try
        {
            Directory.Delete(_testDirectory, recursive: true);
        }
        catch (IOException)
        {
            // Cleanup should not hide the actual test result.
        }
        catch (UnauthorizedAccessException)
        {
            // Cleanup should not hide the actual test result.
        }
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