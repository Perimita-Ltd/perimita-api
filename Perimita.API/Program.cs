using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Perimita.API.Infrastructure.Firebase;
using Perimita.API.Infrastructure.Persistence;
using Perimita.API.Infrastructure.Push;
using Perimita.API.Middleware;
using System.Text;




var builder = WebApplication.CreateBuilder(args);

// ── Controllers ──────────────────────────────────────────────
builder.Services.AddControllers()
    .AddJsonOptions(o =>
        o.JsonSerializerOptions.Converters.Add(
            new System.Text.Json.Serialization.JsonStringEnumConverter()));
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
builder.Services.AddHttpClient<IPushService, ExpoPushService>();

// ── CORS (allow mobile app during dev) ───────────────────────
builder.Services.AddCors(options =>
{
    options.AddPolicy("PerimitaPolicy", policy => 
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader());
});

// ── Firebase Admin (eager init) ─────────────────────────────
var firebaseJson = builder.Configuration["Firebase:ServiceAccountJson"];
var firebasePath = builder.Configuration["Firebase:ServiceAccountPath"];

if (FirebaseApp.DefaultInstance is null)
{
    GoogleCredential credential;

    if (!string.IsNullOrEmpty(firebaseJson))
    {
        // Deployed: JSON provided directly via app settings (base64)
        var json = Encoding.UTF8.GetString(Convert.FromBase64String(firebaseJson));
        credential = GoogleCredential.FromJson(json);
    }
    else if (!string.IsNullOrEmpty(firebasePath))
    {
        // Local dev: file path as before
        var resolved = Path.IsPathRooted(firebasePath)
            ? firebasePath
            : Path.Combine(builder.Environment.ContentRootPath, firebasePath);
        credential = GoogleCredential.FromFile(resolved);
    }
    else throw new InvalidOperationException("No Firebase credential configured.");

    FirebaseApp.Create(new AppOptions { Credential = credential });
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
app.UseMiddleware<DeviceLockMiddleware>();
app.UseAuthorization();
app.MapControllers();

app.Run();