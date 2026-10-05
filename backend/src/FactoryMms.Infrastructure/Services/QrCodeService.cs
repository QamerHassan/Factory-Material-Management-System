using System;
using FactoryMms.Application.Interfaces;
using QRCoder;

namespace FactoryMms.Infrastructure.Services;

public class QrCodeService : IQrCodeService
{
    public byte[] GenerateQrCodePng(string content, int pixelsPerModule = 20)
    {
        if (string.IsNullOrWhiteSpace(content))
            throw new ArgumentException("Content for QR code cannot be empty.", nameof(content));

        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new PngByteQRCode(qrCodeData);
        return qrCode.GetGraphic(pixelsPerModule);
    }
}
