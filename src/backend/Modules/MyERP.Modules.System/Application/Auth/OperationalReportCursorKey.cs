using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using MyERP.Shared.Reporting;

namespace MyERP.Modules.System.Application.Auth;

/// <summary>Derives a separate report HMAC key from the configured JWT secret.</summary>
public sealed class OperationalReportCursorKey(IOptions<JwtOptions> options) : IOperationalReportCursorKey
{
    private byte[]? key;

    public byte[] Key => key ??= HMACSHA256.HashData(
        Encoding.UTF8.GetBytes(options.Value.SigningKey ?? throw new InvalidOperationException("JWT signing key is required.")),
        Encoding.UTF8.GetBytes("MyERP.Operational.ReportCursor.Key.v1"));
}
