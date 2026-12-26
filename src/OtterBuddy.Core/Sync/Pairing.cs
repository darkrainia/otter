using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace OtterBuddy.Core.Sync;

/// <summary>
/// Das gemeinsame Geheimnis von PC und Handy. Daraus entstehen der Ablageort und der Schlüssel; beides kennt nur,
/// wer den QR-Code gescannt hat. In der Cloud liegt ausschließlich Verschlüsseltes.
/// </summary>
public sealed partial class Pairing
{
    const string Prefix = "otter1";
    readonly byte[] _secret, _key, _names;

    public string Project { get; }
    public string Vault { get; }

    Pairing(byte[] secret, string project)
    {
        _secret = secret;
        Project = project;
        byte[] Derive(string info, int n) => HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, n, info: Encoding.UTF8.GetBytes("otter/" + info));
        Vault = Convert.ToHexStringLower(Derive("vault", 20));
        _key = Derive("key", 32);
        _names = Derive("names", 32);
    }

    [GeneratedRegex("^[a-z][a-z0-9-]{4,28}[a-z0-9]$")] private static partial Regex ProjectRx();
    public static bool IsProjectId(string s) => ProjectRx().IsMatch(s);

    public static Pairing Create(string project) => new(RandomNumberGenerator.GetBytes(32), project);

    /// <summary>Inhalt des QR-Codes.</summary>
    public string Code => $"{Prefix}:{Project}:{Convert.ToBase64String(_secret).Replace('+', '-').Replace('/', '_').TrimEnd('=')}";

    public static Pairing? Parse(string? code)
    {
        var p = (code ?? "").Trim().Split(':');
        if (p.Length != 3 || p[0] != Prefix || !IsProjectId(p[1])) return null;
        try
        {
            var b = Convert.FromBase64String(p[2].Replace('-', '+').Replace('_', '/').PadRight((p[2].Length + 3) / 4 * 4, '='));
            return b.Length == 32 ? new Pairing(b, p[1]) : null;
        }
        catch (FormatException) { return null; }
    }

    /// <summary>Dokumentname, der nichts über den Inhalt verrät.</summary>
    public string DocId(string key) => Convert.ToHexStringLower(HMACSHA256.HashData(_names, Encoding.UTF8.GetBytes(key)))[..40];

    public string Seal(string docId, string plain)
    {
        var data = Encoding.UTF8.GetBytes(plain);
        var result = new byte[12 + 16 + data.Length];
        RandomNumberGenerator.Fill(result.AsSpan(0, 12));
        using var aes = new AesGcm(_key, 16);
        aes.Encrypt(result.AsSpan(0, 12), data, result.AsSpan(28), result.AsSpan(12, 16), Encoding.UTF8.GetBytes(docId));
        return Convert.ToBase64String(result);
    }

    /// <returns>null, wenn der Inhalt nicht zu diesem Schlüssel gehört.</returns>
    public string? Open(string docId, string blob)
    {
        try
        {
            var b = Convert.FromBase64String(blob);
            if (b.Length < 28) return null;
            var plain = new byte[b.Length - 28];
            using var aes = new AesGcm(_key, 16);
            aes.Decrypt(b.AsSpan(0, 12), b.AsSpan(28), b.AsSpan(12, 16), plain, Encoding.UTF8.GetBytes(docId));
            return Encoding.UTF8.GetString(plain);
        }
        catch (Exception e) when (e is FormatException or CryptographicException) { return null; }
    }

    /// <summary>Regeln für die Firebase-Konsole: nur dieser eine, nicht erratbare Ort ist offen, alles andere zu.</summary>
    public string Rules => $$"""
        rules_version = '2';
        service cloud.firestore {
          match /databases/{database}/documents {
            match /vaults/{{Vault}}/items/{item} {
              allow read: if true;
              allow create, update: if request.resource.data.keys().hasOnly(['v', 't'])
                && request.resource.data.v is string
                && request.resource.data.v.size() < 40000
                && request.resource.data.t == request.time;
            }
          }
        }
        """;
}
