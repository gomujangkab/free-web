using System.Security.Cryptography;
using System.Text.Json;

namespace PadDeck.Core;

/// <summary>What a licence key says once its signature has been checked.</summary>
public sealed record LicenseInfo(string Plan, string Id, DateTimeOffset Issued)
{
    public bool IsPro => Plan == "pro";
}

/// <summary>
/// Checks a licence key on this PC, with no server: a key is a small payload signed with a private key
/// that only the seller has, and the matching public key is built in here. Keys are made by
/// tools/license.mjs, which also describes the format.
/// </summary>
public static class LicenseKey
{
    public const string Prefix = "PADDECK-";

    /// <summary>ECDSA P-256 public key, SubjectPublicKeyInfo in base64. Printed by "node tools/license.mjs public".</summary>
    public const string PublicKey =
        "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEoIl5Xzc2Mhkzyktwo7KOqZDQijMhCA7UO+RXzWx0GGMnSf059DgK9IpwqVBMQF8LfDy34roPvnmNYaW+SKHcUw==";

    private sealed record Payload(string? Plan, string? Id, long Iat);

    /// <summary>The contents of a key whose signature is right, or null for anything else.</summary>
    public static LicenseInfo? Verify(string? key, string publicKey = PublicKey)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 1000) return null;
        // Keys get pasted from mails and chats: line breaks and spaces inside them mean nothing.
        key = new string(key.Where(c => !char.IsWhiteSpace(c)).ToArray());
        if (!key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return null;
        var parts = key[Prefix.Length..].Split('.');
        if (parts.Length != 2) return null;
        try
        {
            byte[] payload = FromBase64Url(parts[0]), signature = FromBase64Url(parts[1]);
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
            if (!ecdsa.VerifyData(payload, signature, HashAlgorithmName.SHA256)) return null;
            var data = JsonSerializer.Deserialize<Payload>(payload, ConfigStore.Json);
            if (data == null || string.IsNullOrEmpty(data.Plan)) return null;
            return new LicenseInfo(data.Plan, data.Id ?? "", DateTimeOffset.FromUnixTimeSeconds(data.Iat));
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException or JsonException or ArgumentException)
        {
            return null;
        }
    }

    private static byte[] FromBase64Url(string text)
    {
        var padded = text.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(padded + new string('=', (4 - padded.Length % 4) % 4));
    }
}

/// <summary>The licence key kept on this PC (one text file next to the settings).</summary>
public sealed class LicenseStore
{
    private readonly string _path;
    private readonly string _publicKey;
    private volatile LicenseInfo? _info;

    public LicenseStore(string path, string publicKey = LicenseKey.PublicKey)
    {
        _path = path;
        _publicKey = publicKey;
        try
        {
            if (File.Exists(path)) _info = LicenseKey.Verify(File.ReadAllText(path), publicKey);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _info = null;
        }
    }

    /// <summary>The key in use, or null on the free plan.</summary>
    public LicenseInfo? Info => _info;

    public bool IsPro => _info?.IsPro == true;

    /// <summary>Takes a key the user pasted. False, and nothing changes, when it is not a Pro key of ours.</summary>
    /// <exception cref="IOException">The key is right but could not be written to disk.</exception>
    public bool Activate(string? key)
    {
        var info = LicenseKey.Verify(key, _publicKey);
        if (info is not { IsPro: true }) return false;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
        File.WriteAllText(_path, new string(key!.Where(c => !char.IsWhiteSpace(c)).ToArray()));
        _info = info;
        return true;
    }

    /// <summary>Back to the free plan on this PC. The key itself stays valid and can be entered again.</summary>
    public void Remove()
    {
        if (File.Exists(_path)) File.Delete(_path);
        _info = null;
    }
}
