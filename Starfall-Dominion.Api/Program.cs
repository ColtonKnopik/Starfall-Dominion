using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MapAPI.BackgroundServices;
using MapAPI.Data;
using MapAPI.Services;
using MapAPI.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Configure DbContext — SQLite for dev, SQL Server for production
builder.Services.AddDbContext<MapDbContext>(options =>
{
    if (builder.Environment.IsDevelopment())
    {
        options.UseSqlite("Data Source=starfall-dev.db");
    }
    else
    {
        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
        options.UseSqlServer(connectionString, sqlOptions =>
        {
            sqlOptions.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(30),
                errorNumbersToAdd: null
            );
        });
    }
});

// Configure ASP.NET Core Identity
builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireNonAlphanumeric = false;
    options.User.RequireUniqueEmail = true;
    // Email not verified for MVP
    options.SignIn.RequireConfirmedEmail = false;
})
.AddEntityFrameworkStores<MapDbContext>()
.AddDefaultTokenProviders();

// Configure JWT Authentication
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"] ?? "dev-only-secret-key-that-is-long-enough-32bytes!"))
    };
});

builder.Services.AddAuthorization();

// Register game logic service
builder.Services.AddScoped<IGameLogicService, GameLogicService>();

// Register turn timeout background service
builder.Services.AddHostedService<TurnTimeoutService>();

var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:3000", "http://localhost:24678" };

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

// Move DB migration + seeding to a background task so it doesn't block startup
// or crash the app if the DB is slow to wake up
_ = Task.Run(async () =>
{
    var maxAttempts = 5;
    for (int attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(attempt * 2)); // back off each retry

            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<MapDbContext>();

            await db.Database.MigrateAsync();

            if (!await db.Maps.AnyAsync())
            {
                var baseMapCells = new (int Row, int Col, string Terrain)[]
                {
                    (0,0,"land"), (0,1,"land"), (0,2,"land"), (0,3,"mountain"), (0,4,"water"), (0,5,"land"), (0,6,"land"), (0,7,"land"),
                    (1,0,"land"), (1,1,"land"), (1,2,"mountain"), (1,3,"water"), (1,4,"land"), (1,5,"land"), (1,6,"land"), (1,7,"land"),
                    (2,0,"spawn"), (2,1,"land"), (2,2,"land"), (2,3,"water"), (2,4,"land"), (2,5,"land"), (2,6,"land"), (2,7,"land"),
                    (3,0,"land"), (3,1,"land"), (3,2,"land"), (3,3,"water"), (3,4,"flag"), (3,5,"land"), (3,6,"land"), (3,7,"land"),
                    (4,0,"land"), (4,1,"land"), (4,2,"land"), (4,3,"flag"), (4,4,"water"), (4,5,"land"), (4,6,"land"), (4,7,"land"),
                    (5,0,"land"), (5,1,"land"), (5,2,"land"), (5,3,"land"), (5,4,"water"), (5,5,"land"), (5,6,"land"), (5,7,"spawn"),
                    (6,0,"land"), (6,1,"land"), (6,2,"land"), (6,3,"land"), (6,4,"water"), (6,5,"mountain"), (6,6,"land"), (6,7,"land"),
                    (7,0,"land"), (7,1,"land"), (7,2,"land"), (7,3,"water"), (7,4,"mountain"), (7,5,"land"), (7,6,"land"), (7,7,"land"),
                };

                var defaultMap = new Map
                {
                    Name = "Default Map",
                    Description = "The standard battlefield",
                    CreatedAt = DateTime.UtcNow,
                    TerrainCells = baseMapCells.Select(c => new TerrainCell
                    {
                        Row = c.Row,
                        Col = c.Col,
                        TerrainType = c.Terrain
                    }).ToList()
                };

                db.Maps.Add(defaultMap);
                await db.SaveChangesAsync();
            }

            Console.WriteLine("Database migration and seeding completed.");
            break; // success, exit retry loop
        }
        catch (Exception ex)
        {
            Console.WriteLine($"DB init attempt {attempt}/{maxAttempts} failed: {ex.Message}");
            if (attempt == maxAttempts)
                Console.WriteLine("WARNING: DB initialization failed after all retries.");
        }
    }
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowFrontend");
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

// Expose Program type for integration tests
public partial class Program { }
