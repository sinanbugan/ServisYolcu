using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using ServisYolcu.API.BackgroundServices;
using ServisYolcu.API.Middleware;
using ServisYolcu.Core.Interfaces;
using ServisYolcu.Core.Options;
using ServisYolcu.Infrastructure.Data;
using ServisYolcu.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

// Database
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"),
        b => b.MigrationsAssembly("ServisYolcu.Infrastructure")));

// Options
builder.Services.Configure<ReturnPlanOptions>(builder.Configuration.GetSection(ReturnPlanOptions.SectionName));

// Services
builder.Services.AddSingleton<IAppClock, AppClock>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<ICompanyService, CompanyService>();
builder.Services.AddScoped<ITripService, TripService>();
builder.Services.AddScoped<IRouteService, RouteService>();
builder.Services.AddScoped<IMenuService, MenuService>();
builder.Services.AddScoped<IMonthlyReservationService, MonthlyReservationService>();
builder.Services.AddScoped<IReturnPlanService, ReturnPlanService>();
builder.Services.AddScoped<INotificationService, NotificationService>();

// Dönüş kararı vermemiş yolculara yerel cutoff saatinde tek hatırlatma gönderir.
builder.Services.AddHostedService<ReturnReminderService>();

// JWT Authentication
var jwtSettings = builder.Configuration.GetSection("JwtSettings");
var secretKey = jwtSettings["SecretKey"]
    ?? throw new InvalidOperationException("JWT SecretKey is not configured.");

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var principal = context.Principal!;
            if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
                || !int.TryParse(principal.FindFirstValue("CompanyId"), out var companyId))
            {
                context.Fail("Invalid account claims.");
                return;
            }

            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var account = await db.Users.AsNoTracking()
                .Where(u => u.Id == userId && u.IsActive && u.CompanyId == companyId && u.Company.IsActive)
                .Select(u => new { u.Role })
                .SingleOrDefaultAsync(context.HttpContext.RequestAborted);

            if (account is null || principal.FindFirstValue(ClaimTypes.Role) != account.Role.ToString())
                context.Fail("Account access has changed.");
        }
    };

    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwtSettings["Issuer"],
        ValidateAudience = true,
        ValidAudience = jwtSettings["Audience"],
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
});

builder.Services.AddAuthorization();
builder.Services.AddControllers();

// Swagger with JWT support
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Servis Yolcu API",
        Version = "v1",
        Description = "Servis yolcu uygulaması REST API"
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT token giriniz. Örnek: Bearer {token}"
    });

    c.OperationFilter<JwtSecurityOperationFilter>();
});

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? ["http://localhost:3000"])
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

// Support one-off seeding via command line: dotnet run --project ServisYolcu.API -- seed
if (args.Contains("seed"))
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    await Seed.SeedData.InitializeAsync(services);
    Console.WriteLine("Seeding completed.");
    return;
}

// Middleware pipeline
app.UseMiddleware<ExceptionMiddleware>();

app.UseSwagger();
app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "Servis Yolcu API v1"));


//app.UseHttpsRedirection();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Auto-migrate on startup
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

app.Run();
