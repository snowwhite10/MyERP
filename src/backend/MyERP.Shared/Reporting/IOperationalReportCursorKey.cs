namespace MyERP.Shared.Reporting;

/// <summary>Server-side signing key for operational report continuations.</summary>
public interface IOperationalReportCursorKey
{
    byte[] Key { get; }
}
