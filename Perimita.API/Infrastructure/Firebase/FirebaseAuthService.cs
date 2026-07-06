using FirebaseAdmin;
using FirebaseAdmin.Auth;
using Google.Apis.Auth.OAuth2;

namespace Perimita.API.Infrastructure.Firebase;

public interface IFirebaseAuthService
{
    Task<FirebaseTokenResult> VerifyIdTokenAsync(string idToken);
}

public record FirebaseTokenResult(string Uid, string? PhoneNumber);

public class FirebaseAuthService : IFirebaseAuthService
{
    public FirebaseAuthService(IConfiguration config)
    {
        // Initialise only once — FirebaseApp is a process-wide singleton
        if (FirebaseApp.DefaultInstance is null)
        {
            var path = config["Firebase:ServiceAccountPath"]
                ?? throw new InvalidOperationException("Firebase:ServiceAccountPath not configured.");

            FirebaseApp.Create(new AppOptions
            {
                Credential = GoogleCredential.FromFile(path)
            });
        }
    }

    public async Task<FirebaseTokenResult> VerifyIdTokenAsync(string idToken)
    {
        FirebaseToken decoded;
        try
        {
            decoded = await FirebaseAuth.DefaultInstance.VerifyIdTokenAsync(idToken);
        }
        catch (FirebaseAuthException ex)
        {
            throw new UnauthorizedAccessException($"Invalid Firebase token: {ex.AuthErrorCode}", ex);
        }

        // Phone number arrives in the token claims for phone-auth users
        decoded.Claims.TryGetValue("phone_number", out var phoneObj);

        return new FirebaseTokenResult(decoded.Uid, phoneObj?.ToString());
    }
}