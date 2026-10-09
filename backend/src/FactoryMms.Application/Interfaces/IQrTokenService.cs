using System;

namespace FactoryMms.Application.Interfaces;

public record QrTokenPayload(Guid RequestId, string RequestNo, string Nonce, long ExpiresAtUnix);

public record QrTokenValidationResult(bool IsValid, Guid? RequestId, string? RequestNo, string? Nonce, string? ErrorMessage);

public interface IQrTokenService
{
    string GenerateToken(Guid requestId, string requestNo, string nonce, DateTime expiresAt);
    QrTokenValidationResult ValidateToken(string token);
}
