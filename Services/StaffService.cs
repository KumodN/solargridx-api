// Smart Solar Microgrid Trading System - staff account management service.
using MongoDB.Driver;
using SolarGridX.Api.Common;
using SolarGridX.Api.DTOs.Requests;
using SolarGridX.Api.DTOs.Responses;
using SolarGridX.Api.Infrastructure;
using SolarGridX.Api.Models;
using SolarGridX.Api.Models.Enums;

namespace SolarGridX.Api.Services;

public sealed class StaffService(
    MongoContext db,
    IPasswordService passwords,
    ILogger<StaffService> logger
)
{
    // Returns staff accounts (Backoffice and GridOperator) to Backoffice administrators.
    public async Task<List<UserResponse>> GetStaffUsersAsync(CancellationToken ct)
    {
        var staffUsers = await db
            .Users.Find(x => x.Role == UserRole.Backoffice || x.Role == UserRole.GridOperator)
            .SortByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

        return staffUsers.Select(x => x.ToResponse()).ToList();
    }

    // Creates only Backoffice or GridOperator accounts; Prosumer accounts use public registration.
    public async Task<UserResponse> CreateStaffAsync(
        CreateUserRequest request,
        CancellationToken ct
    )
    {
        if (request.Role == UserRole.Prosumer)
            throw new ApiException(422, "Prosumer accounts must be created through registration.");

        var email = NormalizeEmail(request.Email);
        if (await db.Users.Find(x => x.Email == email).AnyAsync(ct))
            throw new ApiException(409, "Email address is already in use.");

        var user = new User
        {
            Email = email,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            PasswordHash = passwords.Hash(request.Password),
            Role = request.Role,
            AccountStatus = AccountStatus.Active,
        };

        await db.Users.InsertOneAsync(user, cancellationToken: ct);
        logger.LogInformation("Staff account created for {Email} with role {Role}", email, request.Role);
        return user.ToResponse();
    }

    private static string NormalizeEmail(string value) => value.Trim().ToLowerInvariant();
}
