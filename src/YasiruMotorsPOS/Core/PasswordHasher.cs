using System.Security.Cryptography;

namespace YasiruMotorsPOS.Core;

/// <summary>PBKDF2-SHA256 password hashing. Format: PBKDF2$iterations$salt$hash</summary>
public static class PasswordHasher
{
    private const int Iterations = 100_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    public static string Hash(string password)
    {
        var salt = new byte[SaltSize];
        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
        var hash = Derive(password, salt, Iterations);
        return $"PBKDF2${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string stored)
    {
        if (string.IsNullOrEmpty(stored)) return false;
        var parts = stored.Split('$');
        if (parts.Length != 4 || parts[0] != "PBKDF2") return false;
        if (!int.TryParse(parts[1], out var iterations)) return false;
        var salt = Convert.FromBase64String(parts[2]);
        var expected = Convert.FromBase64String(parts[3]);
        var actual = Derive(password ?? "", salt, iterations);
        if (actual.Length != expected.Length) return false;
        int diff = 0;
        for (int i = 0; i < actual.Length; i++) diff |= actual[i] ^ expected[i];
        return diff == 0;
    }

    private static byte[] Derive(string password, byte[] salt, int iterations)
    {
#if NET
        return Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, HashSize);
#else
        using var kdf = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256);
        return kdf.GetBytes(HashSize);
#endif
    }
}
