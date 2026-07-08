using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Perimita.API.Infrastructure.Firebase;
using Perimita.API.Infrastructure.Persistence;
using Perimita.API.Middleware;
using System.Text;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;




var builder = WebApplication.CreateBuilder(args);

// ── Controllers ──────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
//
// ── Database ─────────────────────────────────────────────────
builder.Services.AddDbContext<PerimitaDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// ── JWT Auth ─────────────────────────────────────────────────
var jwtSecret = builder.Configuration["Jwt:Secret"]!;
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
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
                Encoding.UTF8.GetBytes(jwtSecret))
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("ResidentOnly", p => p.RequireRole("Resident"))
    .AddPolicy("GuardOnly", p => p.RequireRole("Guard"))
    .AddPolicy("AdminOnly", p => p.RequireRole("Admin"))
    .AddPolicy("Staff", p => p.RequireRole("Guard", "Admin"));
builder.Services.AddSingleton<IFirebaseAuthService, FirebaseAuthService>();

// ── CORS (allow mobile app during dev) ───────────────────────
builder.Services.AddCors(options =>
{
    options.AddPolicy("PerimitaPolicy", policy =>
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader());
});

// ── Firebase Admin (eager init) ─────────────────────────────
var firebasePath = builder.Configuration["Firebase:ServiceAccountPath"]
    ?? throw new InvalidOperationException("Firebase:ServiceAccountPath not configured.");

var resolvedPath = Path.IsPathRooted(firebasePath)
    ? firebasePath
    : Path.Combine(builder.Environment.ContentRootPath, firebasePath);

if (FirebaseApp.DefaultInstance is null)
{
    FirebaseApp.Create(new AppOptions
    {
        Credential = GoogleCredential.FromFile(resolvedPath)
    });
}
var app = builder.Build();

// ── Middleware pipeline ───────────────────────────────────────
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseMiddleware<ExceptionMiddleware>();
app.UseCors("PerimitaPolicy");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();