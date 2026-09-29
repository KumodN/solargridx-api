// =============================================================================
// File   : ReservationLookupServiceTests.cs
// Purpose: Unit tests for ReservationLookupService helper guards.
// Author : Member 3
// Date   : 2026-09-29
// =============================================================================
using SolarGridX.Api.Integrations;

namespace SolarGridX.Api.Tests;

public sealed class ReservationLookupServiceTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task HasActiveReservationsAsync_WithNullOrWhitespaceStationId_ReturnsFalse(string? stationId)
    {
        var sut = new ReservationLookupService(null!);
        var result = await sut.HasActiveReservationsAsync(stationId!, CancellationToken.None);
        Assert.False(result);
    }
}
