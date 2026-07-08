using System.Security.Cryptography;

namespace Perimita.API.Application.Access;

public static class AccessCodeGenerator
{
    // No 0/O, 1/I/L — unambiguous when read aloud at a gate
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    public static string Generate()
    {
        var chars = new char[6];
        var bytes = RandomNumberGenerator.GetBytes(6);
        for (var i = 0; i < 6; i++)
            chars[i] = Alphabet[bytes[i] % Alphabet.Length];
        return $"PRM-{new string(chars)}";
    }
}