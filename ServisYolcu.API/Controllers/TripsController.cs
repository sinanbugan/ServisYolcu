using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServisYolcu.Infrastructure.Data;
using ServisYolcu.Core.DTOs.Trip;
using ServisYolcu.Core.Enums;
using ServisYolcu.Core.Interfaces;

namespace ServisYolcu.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TripsController : ControllerBase
{
    private readonly ITripService _tripService;

    public TripsController(ITripService tripService)
    {
        _tripService = tripService;
    }

    private int CompanyId => int.Parse(User.FindFirstValue("CompanyId")!);

    [HttpGet]
    [Authorize]
    public async Task<ActionResult<IEnumerable<TripDto>>> GetAvailable([FromQuery] TripDirection? direction)
    {
        var companyId = int.Parse(User.FindFirstValue("CompanyId")!);
        var passengerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var trips = await _tripService.GetAvailableTripsAsync(companyId, passengerId, direction);
        return Ok(trips);
    }

    /// <remarks>
    /// Manifesto yolcu ad-soyad ve telefonlarını içerir; anonim erişime kapalıdır.
    /// <paramref name="date"/> verilmezse şirketin yerel takvimine göre bugün kullanılır.
    /// </remarks>
    [HttpGet("{id}")]
    [Authorize]
    public async Task<ActionResult<TripDetailDto>> GetById(int id, [FromQuery] DateOnly? date, [FromServices] AppDbContext db)
    {
        if (!await db.Trips.AnyAsync(t => t.Id == id && t.Route.CompanyId == CompanyId)) return NotFound();
        var trip = await _tripService.GetTripDetailAsync(id, date);
        if (trip is null) return NotFound();
        return Ok(trip);
    }

    [HttpPost]
    [Authorize(Roles = "Driver,Admin")]
    public async Task<ActionResult<TripDto>> Create([FromBody] CreateTripDto dto, [FromServices] AppDbContext db)
    {
        if (!await db.Routes.AnyAsync(r => r.Id == dto.RouteId && r.CompanyId == CompanyId)) return NotFound();
        var currentUserId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        int driverId;
        if (User.IsInRole("Driver"))
        {
            // Drivers always create trips for themselves
            driverId = currentUserId;
        }
        else if (User.IsInRole("Admin"))
        {
            // Admins must explicitly provide a DriverId
            if (!dto.DriverId.HasValue || dto.DriverId.Value <= 0)
            {
                return BadRequest(new { error = "Şoför bilgisi gereklidir." });
            }
            driverId = dto.DriverId.Value;
        }
        else
        {
            // Fallback for any other allowed roles: use current user
            driverId = (dto.DriverId.HasValue && dto.DriverId.Value > 0) ? dto.DriverId.Value : currentUserId;
        }

        if (!await db.Users.AnyAsync(u => u.Id == driverId && u.CompanyId == CompanyId
            && u.Role == UserRole.Driver && u.IsActive)) return NotFound();

        var trip = await _tripService.CreateTripAsync(driverId, dto);
        return CreatedAtAction(nameof(GetById), new { id = trip.Id }, trip);
    }

    [HttpGet("my-trips")]
    [Authorize(Roles = "Driver,Admin")]
    public async Task<ActionResult<IEnumerable<TripDto>>> GetMyTrips([FromQuery] TripDirection? direction)
    {
        var driverId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var trips = await _tripService.GetDriverTripsAsync(driverId, direction);
        return Ok(trips);
    }

    [HttpPost("reservations")]
    [Authorize(Roles = "Passenger,Admin")]
    public async Task<ActionResult<ReservationDto>> CreateReservation([FromBody] CreateReservationDto dto)
    {
        var passengerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var reservation = await _tripService.CreateReservationAsync(passengerId, dto);
        return CreatedAtAction(nameof(GetById), new { id = reservation.TripId }, reservation);
    }

    [HttpGet("my-reservations")]
    [Authorize(Roles = "Passenger,Admin")]
    public async Task<ActionResult<IEnumerable<ReservationDto>>> GetMyReservations()
    {
        var passengerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var reservations = await _tripService.GetPassengerReservationsAsync(passengerId);
        return Ok(reservations);
    }

    [HttpDelete("reservations/{reservationId}")]
    [Authorize(Roles = "Passenger,Admin")]
    public async Task<IActionResult> CancelReservation(int reservationId)
    {
        var passengerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await _tripService.CancelReservationAsync(passengerId, reservationId);
        return NoContent();
    }

    [HttpGet("outbound-day-choice")]
    [Authorize(Roles = "Passenger,Admin")]
    public async Task<ActionResult<OutboundDayChoiceDto?>> GetOutboundDayChoice([FromQuery] DateOnly date)
    {
        var passengerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var choice = await _tripService.GetOutboundDayChoiceAsync(passengerId, date);
        return Ok(choice);
    }

    [HttpPost("outbound-day-choice")]
    [Authorize(Roles = "Passenger,Admin")]
    public async Task<ActionResult<OutboundDayChoiceDto>> UpsertOutboundDayChoice([FromBody] UpsertOutboundDayChoiceDto dto)
    {
        var passengerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var choice = await _tripService.UpsertOutboundDayChoiceAsync(passengerId, dto);
        return Ok(choice);
    }

    [HttpDelete("outbound-day-choice")]
    [Authorize(Roles = "Passenger,Admin")]
    public async Task<IActionResult> ClearOutboundDayChoice([FromQuery] DateOnly date)
    {
        var passengerId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        await _tripService.ClearOutboundDayChoiceAsync(passengerId, date);
        return NoContent();
    }
}
