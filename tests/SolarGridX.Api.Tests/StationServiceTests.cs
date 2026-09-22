// =============================================================================
// File   : StationServiceTests.cs
// Purpose: Unit tests for StationService business rules.
//          Uses Moq to mock IStationRepository and IReservationLookupService so
//          no MongoDB or network calls are needed during the test run.
//          Covers the deactivation-block rule and key validation paths.
// Author : Member 2
// Date   : 2026-09-21
// =============================================================================
using Moq;
using SolarGridX.Api.Common;
using SolarGridX.Api.DTOs.Requests;
using SolarGridX.Api.Integrations;
using SolarGridX.Api.Models;
using SolarGridX.Api.Models.Enums;
using SolarGridX.Api.Repositories;
using SolarGridX.Api.Services;

namespace SolarGridX.Api.Tests;

public sealed class StationServiceTests
{
    // Shared helpers — builds a service instance with fresh mocks per test.
    private static (StationService service,
                    Mock<IStationRepository> repoMock,
                    Mock<IReservationLookupService> lookupMock) BuildSut()
    {
        var repoMock = new Mock<IStationRepository>(MockBehavior.Strict);
        var lookupMock = new Mock<IReservationLookupService>(MockBehavior.Strict);
        var service = new StationService(repoMock.Object, lookupMock.Object);
        return (service, repoMock, lookupMock);
    }

    // Returns a minimal valid SolarStation document to reuse across arrange sections.
    private static SolarStation BuildStation(string id = "SGX-01") => new()
    {
        StationId = id,
        Name = "Test Station",
        Location = new GeoPoint { Coordinates = [80.0, 7.0] },
        CapacityKwh = 100,
        AvailableBatteryStorageSlots = 4,
        Status = StationStatus.Active,
        Schedule = new OperationalSchedule(),
    };

    // ── Test 1 ────────────────────────────────────────────────────────────────
    // Deactivation must be blocked with 409 when the reservation lookup reports
    // at least one active (Pending or Approved) reservation for the station.
    [Fact]
    public async Task Deactivate_WithActiveReservations_Throws409()
    {
        var (sut, repoMock, lookupMock) = BuildSut();
        var station = BuildStation();

        // Arrange: station is found, lookup says active reservations exist.
        repoMock.Setup(r => r.FindByStationIdAsync("SGX-01", It.IsAny<CancellationToken>()))
                .ReturnsAsync(station);
        lookupMock.Setup(l => l.HasActiveReservationsAsync("SGX-01", It.IsAny<CancellationToken>()))
                  .ReturnsAsync(true);

        // Act & Assert: service must throw 409 before touching the status field.
        var ex = await Assert.ThrowsAsync<ApiException>(
            () => sut.DeactivateAsync("SGX-01", CancellationToken.None));

        Assert.Equal(409, ex.StatusCode);
        Assert.Contains("active reservations", ex.Message, StringComparison.OrdinalIgnoreCase);

        // Verify UpdateStatusAsync was never called — the guard fired correctly.
        repoMock.Verify(
            r => r.UpdateStatusAsync(It.IsAny<string>(), It.IsAny<StationStatus>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ── Test 2 ────────────────────────────────────────────────────────────────
    // When no active reservations exist, deactivation must succeed and call
    // UpdateStatusAsync with Deactivated — the full happy path.
    [Fact]
    public async Task Deactivate_WithNoReservations_CallsUpdateStatus()
    {
        var (sut, repoMock, lookupMock) = BuildSut();
        var station = BuildStation();

        // Arrange: station found, no blocking reservations.
        repoMock.Setup(r => r.FindByStationIdAsync("SGX-01", It.IsAny<CancellationToken>()))
                .ReturnsAsync(station);
        lookupMock.Setup(l => l.HasActiveReservationsAsync("SGX-01", It.IsAny<CancellationToken>()))
                  .ReturnsAsync(false);
        repoMock.Setup(r => r.UpdateStatusAsync(
                    "SGX-01", StationStatus.Deactivated, It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

        // Act: should complete without throwing.
        await sut.DeactivateAsync("SGX-01", CancellationToken.None);

        // Assert: exactly one status update for Deactivated was issued.
        repoMock.Verify(
            r => r.UpdateStatusAsync("SGX-01", StationStatus.Deactivated, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ── Test 3 ────────────────────────────────────────────────────────────────
    // Creating a station with a StationId that already exists must throw 409 Conflict.
    [Fact]
    public async Task Create_WithDuplicateStationId_Throws409()
    {
        var (sut, repoMock, _) = BuildSut();

        var request = new CreateStationRequest
        {
            StationId = "SGX-01",
            Name = "Duplicate Station",
            Latitude = 7.0,
            Longitude = 80.0,
            CapacityKwh = 50,
            AvailableBatteryStorageSlots = 2,
        };

        // Arrange: ExistsAsync reports the ID is already taken.
        repoMock.Setup(r => r.ExistsAsync("SGX-01", It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);

        // Act & Assert: 409 must be thrown; InsertAsync must never be called.
        var ex = await Assert.ThrowsAsync<ApiException>(
            () => sut.CreateAsync(request, CancellationToken.None));

        Assert.Equal(409, ex.StatusCode);
        Assert.Contains("SGX-01", ex.Message);

        repoMock.Verify(
            r => r.InsertAsync(It.IsAny<SolarStation>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ── Test 4 ────────────────────────────────────────────────────────────────
    // A latitude value outside [-90, 90] must be rejected with 422 before any
    // repository call — validation lives in the service, not the DTO annotations.
    [Fact]
    public async Task Create_WithInvalidLatitude_Throws422()
    {
        var (sut, repoMock, _) = BuildSut();

        var request = new CreateStationRequest
        {
            StationId = "SGX-99",
            Name = "Bad Coords",
            Latitude = 95.0,   // out of valid WGS-84 range
            Longitude = 80.0,
            CapacityKwh = 50,
            AvailableBatteryStorageSlots = 2,
        };

        // Act & Assert: 422 before any repo interaction.
        var ex = await Assert.ThrowsAsync<ApiException>(
            () => sut.CreateAsync(request, CancellationToken.None));

        Assert.Equal(422, ex.StatusCode);
        Assert.Contains("Latitude", ex.Message, StringComparison.OrdinalIgnoreCase);

        // No DB call should have been made.
        repoMock.Verify(
            r => r.ExistsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ── Test 5 ────────────────────────────────────────────────────────────────
    // A schedule containing duplicate day entries must be rejected with 422
    // when passed to UpdateScheduleAsync — the service enforces this, not the DTO.
    [Fact]
    public async Task UpdateSchedule_WithDuplicateDays_Throws422()
    {
        var (sut, repoMock, _) = BuildSut();

        // Two entries for Monday — invalid schedule.
        var request = new UpdateScheduleRequest
        {
            Schedule = new OperationalSchedule
            {
                Days =
                [
                    new DailyHours { Day = DayOfWeek.Monday,
                                     Open = new TimeOnly(8, 0),
                                     Close = new TimeOnly(17, 0) },
                    new DailyHours { Day = DayOfWeek.Monday,
                                     Open = new TimeOnly(9, 0),
                                     Close = new TimeOnly(18, 0) },
                ],
            },
        };

        // Act & Assert: 422 before any DB call — station lookup never happens.
        var ex = await Assert.ThrowsAsync<ApiException>(
            () => sut.UpdateScheduleAsync("SGX-01", request, CancellationToken.None));

        Assert.Equal(422, ex.StatusCode);
        Assert.Contains("duplicate", ex.Message, StringComparison.OrdinalIgnoreCase);

        repoMock.Verify(
            r => r.FindByStationIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
