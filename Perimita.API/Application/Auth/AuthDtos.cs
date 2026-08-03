namespace Perimita.API.Application.Auth;

public record VerifyRequest(string FirebaseToken, string DeviceId);

public record VerifyResponse(
    string AccessToken,
    string Role,
    string Name,
    Guid EstateId,
    string EstateName,
    bool ProfileCompleted);