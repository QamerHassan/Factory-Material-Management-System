using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FactoryMms.Application.Interfaces;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FactoryMms.Infrastructure.Services;

public class QrTokenService : IQrTokenService
{
    private readonly byte[] _secretBytes;
    private readonly bool _allowLegacyPlainToken;
    private readonly ILogger<QrTokenService> _logger;

    public QrTokenService(IConfiguration configuration, IHostEnvironment environment, ILogger<QrTokenService> logger)
    {
        _logger = logger;
        var secret = configuration["QrConfig:Secret"];

        if (string.IsNullOrWhiteSpace(secret) || secret == "CHANGE_ME_IN_PRODUCTION")
        {
            if (!environment.IsDevelopment())
            {
                throw new InvalidOperationException("QrConfig:Secret must be configured with a secure non-placeholder key in non-Development environments.");
            }
            secret = "DefaultDevelopmentQrSecretKey1234567890!@#$";
        }

        _secretBytes = Encoding.UTF8.GetBytes(secret);
        _allowLegacyPlainToken = configuration.GetValue<bool>("QrConfig:AllowLegacyPlainToken", false);
    }

    private class TokenPayloadModel
    {
        public Guid Rid { get; set; }
        public string No { get; set; } = "";
        public string Nonce { get; set; } = "";
        public long Exp { get; set; }
    }

    public string GenerateToken(Guid requestId, string requestNo, string nonce, DateTime expiresAt)
    {
        var unixExp = new DateTimeOffset(DateTime.SpecifyKind(expiresAt, DateTimeKind.Utc)).ToUnixTimeSeconds();
        var model = new TokenPayloadModel
        {
            Rid = requestId,
            No = requestNo,
            Nonce = nonce,
            Exp = unixExp
        };

        var json = JsonSerializer.Serialize(model);
        var payloadB64 = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(json));

        using var hmac = new HMACSHA256(_secretBytes);
        var sigBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(payloadB64));
        var sigB64 = WebEncoders.Base64UrlEncode(sigBytes);

        return $"{payloadB64}.{sigB64}";
    }

    public QrTokenValidationResult ValidateToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return new QrTokenValidationResult(false, null, null, null, "QR token is required");
        }

        var parts = token.Split('.');
        if (parts.Length != 2)
        {
            if (_allowLegacyPlainToken)
            {
                // Allow plain request_no in legacy/compatibility mode
                return new QrTokenValidationResult(true, null, token.Trim(), null, null);
            }
            return new QrTokenValidationResult(false, null, null, null, "Invalid or legacy QR token format. Cryptographic signature required.");
        }

        var payloadB64 = parts[0];
        var sigB64 = parts[1];

        byte[] providedSig;
        try
        {
            providedSig = WebEncoders.Base64UrlDecode(sigB64);
        }
        catch
        {
            return new QrTokenValidationResult(false, null, null, null, "Invalid QR token signature encoding");
        }

        using var hmac = new HMACSHA256(_secretBytes);
        var expectedSig = hmac.ComputeHash(Encoding.UTF8.GetBytes(payloadB64));

        if (!CryptographicOperations.FixedTimeEquals(providedSig, expectedSig))
        {
            return new QrTokenValidationResult(false, null, null, null, "QR token signature verification failed (tampered or counterfeit)");
        }

        TokenPayloadModel? payload;
        try
        {
            var jsonBytes = WebEncoders.Base64UrlDecode(payloadB64);
            var json = Encoding.UTF8.GetString(jsonBytes);
            payload = JsonSerializer.Deserialize<TokenPayloadModel>(json);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse QR token payload JSON");
            return new QrTokenValidationResult(false, null, null, null, "Invalid QR token payload");
        }

        if (payload == null)
        {
            return new QrTokenValidationResult(false, null, null, null, "Empty QR token payload");
        }

        var currentUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (currentUnix > payload.Exp)
        {
            return new QrTokenValidationResult(false, payload.Rid, payload.No, payload.Nonce, "QR token has expired");
        }

        return new QrTokenValidationResult(true, payload.Rid, payload.No, payload.Nonce, null);
    }
}
