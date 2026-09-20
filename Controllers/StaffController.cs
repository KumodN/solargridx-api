// Smart Solar Microgrid Trading System - staff management endpoints.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SolarGridX.Api.DTOs.Requests;
using SolarGridX.Api.DTOs.Responses;
using SolarGridX.Api.Models.Enums;
using SolarGridX.Api.Services;

namespace SolarGridX.Api.Controllers;

[ApiController]
[Route("api/staff")]
[Authorize(Roles = nameof(UserRole.Backoffice))]
public sealed class StaffController(StaffService staffService) : ControllerBase
{
    // Retrieves all Backoffice and Grid Operator staff accounts.
    [HttpGet]
    public async Task<ActionResult<List<UserResponse>>> GetAll(CancellationToken ct)
    {
        var staffList = await staffService.GetStaffUsersAsync(ct);
        return Ok(staffList);
    }

    // Creates an active Backoffice or Grid Operator account.
    [HttpPost]
    public async Task<ActionResult<UserResponse>> Create(
        CreateUserRequest request,
        CancellationToken ct)
    {
        var user = await staffService.CreateStaffAsync(request, ct);
        return StatusCode(StatusCodes.Status201Created, user);
    }
}
