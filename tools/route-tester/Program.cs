using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ServisYolcu.API.Controllers;
using ServisYolcu.Core.DTOs.Route;
using ServisYolcu.Core.DTOs.Trip;
using ServisYolcu.Core.Entities;
using ServisYolcu.Core.Interfaces;
using ServisYolcu.Infrastructure.Data;
using ServisYolcu.Infrastructure.Services;

Console.WriteLine("Starting route->trip test...");

var services = new ServiceCollection();

services.AddDbContext<AppDbContext>(opt => opt.UseInMemoryDatabase("RouteTestDb"));
services.AddScoped<IRouteService, RouteService>();
services.AddScoped<ITripService, TripService>();
services.AddScoped<IAppClock, TestClock>();

var provider = services.BuildServiceProvider();

using var scope = provider.CreateScope();
var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

// Seed company and user (driver id = 14)
var company = new Company { Name = "TestCo", CompanyCode = "TC" };
db.Companies.Add(company);
await db.SaveChangesAsync();

var driver = new User
{
    Id = 14,
    FirstName = "Driver",
    LastName = "Fourteen",
    Email = "driver14@example.com",
    PasswordHash = "x",
    PhoneNumber = "",
    Role = ServisYolcu.Core.Enums.UserRole.Driver,
    CompanyId = company.Id
};

// Ensure user id is 14 by setting key and disabling identity (InMemory allows explicit keys)
db.Users.Add(driver);
await db.SaveChangesAsync();

var routeService = scope.ServiceProvider.GetRequiredService<IRouteService>();
var tripService = scope.ServiceProvider.GetRequiredService<ITripService>();

var controller = new RoutesController(routeService, tripService);

// Build ClaimsPrincipal for driver 14 and companyId
var claims = new List<Claim>
{
    new Claim(ClaimTypes.NameIdentifier, "14"),
    new Claim("CompanyId", company.Id.ToString()),
    new Claim(ClaimTypes.Role, "Driver")
};
var user = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
controller.ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext
{
    HttpContext = new DefaultHttpContext { User = user }
};

// Create route DTO with 3 stops
var createDto = new CreateRouteDto
{
    Name = "Test Route",
    StartPoint = "A",
    EndPoint = "B",
    PricePerSeat = 10m,
    Stops = new List<ServisYolcu.Core.DTOs.Route.CreateStopDto>
    {
        new() { Name = "Stop 1", Order = 1 },
        new() { Name = "Stop 2", Order = 2 },
        new() { Name = "Stop 3", Order = 3 },
    }
};

var actionResult = await controller.Create(createDto);

// Query trips for driver 14
var trips = await db.Trips.Include(t => t.Route).Where(t => t.DriverId == 14).ToListAsync();

Console.WriteLine($"Trips created for driver 14: {trips.Count}");
foreach (var t in trips)
{
    Console.WriteLine($"TripId={t.Id}, RouteId={t.RouteId}, RouteName={t.Route?.Name}, Direction={t.Direction}, Departure={t.DepartureTime}");
}

Console.WriteLine("Done.");

public class TestClock : IAppClock
{
    public TimeZoneInfo TimeZone => TimeZoneInfo.Utc;
    public DateTimeOffset LocalNow => DateTimeOffset.UtcNow;
    public DateOnly LocalToday => DateOnly.FromDateTime(DateTime.UtcNow);
}
