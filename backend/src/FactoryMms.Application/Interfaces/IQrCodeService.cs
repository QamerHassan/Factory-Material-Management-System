using System;

namespace FactoryMms.Application.Interfaces;

public interface IQrCodeService
{
    byte[] GenerateQrCodePng(string content, int pixelsPerModule = 20);
}
