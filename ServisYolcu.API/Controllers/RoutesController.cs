using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServisYolcu.Infrastructure.Data;
using ServisYolcu.Core.DTOs.Route;
using ServisYolcu.Core.Interfaces;
using ServisYolcu.Core.DTOs.Trip;

namespace ServisYolcu.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RoutesController : ControllerBase
{
    private readonly IRouteService _routeService;
    private readonly ITripService _tripService;

    public RoutesController(IRouteService routeService, ITripService tripService)
    {
        _routeService = routeService;
        _tripService = tripService;
    }

    private int CompanyId => int.Parse(User.FindFirstValue("CompanyId")!);

    [HttpGet]
    [Authorize]
    public async Task<ActionResult<IEnumerable<RouteDto>>> GetAll()
    {
        var companyId = int.Parse(User.FindFirstValue("CompanyId")!);
        var routes = await _routeService.GetAllRoutesAsync(companyId);
        return Ok(routes);
    }

    [HttpGet("{id:int}")]
    [Authorize]
    public async Task<ActionResult<RouteDto>> GetById(int id, [FromServices] AppDbContext db)
    {
        if (!await db.Routes.AnyAsync(r => r.Id == id && r.CompanyId == CompanyId)) return NotFound();
        var route = await _routeService.GetRouteByIdAsync(id);
        if (route is null) return NotFound();
        return Ok(route);
    }

    [HttpPost]
    [Authorize(Roles = "Admin,Driver")]
    public async Task<ActionResult<RouteDto>> Create([FromBody] CreateRouteDto dto)
    {
        var companyId = int.Parse(User.FindFirstValue("CompanyId")!);
        var route = await _routeService.CreateRouteAsync(companyId, dto);

        // If the creator is a driver, create default trips for both directions.
        if (User.IsInRole("Driver"))
        {
            var driverId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

            // sensible defaults for automatic trips; adjust if you prefer different values
            var defaultSeats = 20;
            var defaultDeparture = DateTime.UtcNow;

            var forwardTrip = new CreateTripDto
            {
                RouteId = route.Id,
                DepartureTime = defaultDeparture,
                TotalSeats = defaultSeats,
                DriverId = driverId
            };

            await _tripService.CreateTripAsync(driverId, forwardTrip);

            if (route.ReverseRouteId.HasValue)
            {
                var returnTrip = new CreateTripDto
                {
                    RouteId = route.ReverseRouteId.Value,
                    DepartureTime = defaultDeparture,
                    TotalSeats = defaultSeats,
                    DriverId = driverId
                };

                await _tripService.CreateTripAsync(driverId, returnTrip);
            }
        }

        return CreatedAtAction(nameof(GetById), new { id = route.Id }, route);
    }

    // --- Durak endpoint'leri ---

    [HttpPost("{routeId:int}/stops")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<StopDto>> AddStop(int routeId, [FromBody] UpsertStopDto dto, [FromServices] AppDbContext db)
    {
        if (!await db.Routes.AnyAsync(r => r.Id == routeId && r.CompanyId == CompanyId)) return NotFound();
        var stop = await _routeService.AddStopAsync(routeId, dto);
        return CreatedAtAction(nameof(GetById), new { id = routeId }, stop);
    }

    [HttpPut("stops/{stopId:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<StopDto>> UpdateStop(int stopId, [FromBody] UpsertStopDto dto, [FromServices] AppDbContext db)
    {
        if (!await db.Stops.AnyAsync(s => s.Id == stopId && s.Route.CompanyId == CompanyId)) return NotFound();
        var stop = await _routeService.UpdateStopAsync(stopId, dto);
        return Ok(stop);
    }

    [HttpDelete("stops/{stopId:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteStop(int stopId, [FromServices] AppDbContext db)
    {
        if (!await db.Stops.AnyAsync(s => s.Id == stopId && s.Route.CompanyId == CompanyId)) return NotFound();
        await _routeService.DeleteStopAsync(stopId);
        return NoContent();
    }
}
