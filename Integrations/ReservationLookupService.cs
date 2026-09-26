// File: ReservationLookupService.cs
// Author: Member 2
// Date: 2026-09-24
// Description: MongoDB-backed reservation lookup used by station lifecycle rules.
// References: IReservationLookupService, MongoContext, and EnergyReservation statuses.
using MongoDB.Driver;
using SolarGridX.Api.Infrastructure;
using SolarGridX.Api.Models;
using SolarGridX.Api.Models.Enums;

namespace SolarGridX.Api.Integrations;

public sealed class ReservationLookupService(MongoContext db) : IReservationLookupService
{
    private static readonly ReservationStatus[] ActiveStatuses =
    [
        ReservationStatus.Pending,
        ReservationStatus.Approved,
    ];

    // Returns true when pending or approved reservations still block station deactivation.
    public Task<bool> HasActiveReservationsAsync(string stationId, CancellationToken ct) =>
        db.Reservations
            .Find(x =>
                x.StationId == stationId.Trim().ToUpperInvariant()
                && ActiveStatuses.Contains(x.Status))
            .AnyAsync(ct);
}