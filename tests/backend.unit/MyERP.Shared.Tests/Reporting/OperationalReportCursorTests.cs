using System.Security.Cryptography;
using MyERP.Shared.Reporting;

namespace MyERP.Shared.Tests.Reporting;

public sealed class OperationalReportCursorTests
{
    private static readonly byte[] Key = SHA256.HashData("operational-report-test-key"u8.ToArray());
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 16, 0, 0, TimeSpan.Zero);
    private static readonly OperationalReportBinding Binding = new(7, new string('a', 64),
        OperationalReportKind.PurchaseOrderTracking, new DateOnly(2028, 2, 1), new DateOnly(2028, 2, 29),
        11, 13, true, 2);
    private static readonly OperationalReportPosition Position = new(9, 17, 2);

    [Fact]
    public void ValidTokenRoundTripsAndPreservesPosition()
    {
        var issued = OperationalReportCursor.Issue(Binding, Position, Key);
        Assert.Equal(OperationalCursorStatus.Ok, issued.Status);
        var opened = OperationalReportCursor.Validate(issued.Token, Binding, Key, Now, Now.AddMinutes(10));
        Assert.Equal(OperationalCursorStatus.Ok, opened.Status);
        Assert.Equal(Position, opened.Position);
        Assert.DoesNotContain("PurchaseOrderTracking", issued.Token!);
    }

    [Fact]
    public void TamperingAndMalformedEncodingAreRejectedBeforeExpiry()
    {
        var token = OperationalReportCursor.Issue(Binding, Position, Key).Token!;
        var changed = token[..^1] + (token[^1] == 'A' ? "B" : "A");
        Assert.Equal(OperationalCursorStatus.Rejected,
            OperationalReportCursor.Validate(changed, Binding, Key, Now, Now).Status);
        Assert.Equal(OperationalCursorStatus.Rejected,
            OperationalReportCursor.Validate("A=.x", Binding, Key, Now, Now).Status);
        Assert.Equal(OperationalCursorStatus.Rejected,
            OperationalReportCursor.Validate(new string('A', 1025), Binding, Key, Now, Now).Status);
        Assert.Equal(OperationalCursorStatus.Rejected,
            OperationalReportCursor.Validate(null, Binding, Key, Now, Now).Status);
    }

    [Fact]
    public void EveryAuthorityAndFilterBindingMustMatch()
    {
        var token = OperationalReportCursor.Issue(Binding, Position, Key).Token!;
        var changed = new[]
        {
            Binding with { CompanyId = 8 }, Binding with { ActorScopeDigest = new string('b', 64) },
            Binding with { Kind = OperationalReportKind.SalesOrderTracking },
            Binding with { From = new DateOnly(2028, 2, 2) },
            Binding with { Through = new DateOnly(2028, 2, 28) },
            Binding with { PartnerId = 12 }, Binding with { ItemId = 14 },
            Binding with { OpenOnly = false }, Binding with { PageSize = 3 }
        };
        foreach (var request in changed)
            Assert.Equal(OperationalCursorStatus.Rejected,
                OperationalReportCursor.Validate(token, request, Key, Now, Now.AddMinutes(10)).Status);
    }

    [Fact]
    public void ExpiredOrMissingManifestIsConflictAndBoundaryIsInclusive()
    {
        var token = OperationalReportCursor.Issue(Binding, Position, Key).Token!;
        Assert.Equal(OperationalCursorStatus.Expired,
            OperationalReportCursor.Validate(token, Binding, Key, Now, Now).Status);
        Assert.Equal(OperationalCursorStatus.Expired,
            OperationalReportCursor.Validate(token, Binding, Key, Now, null).Status);
        Assert.Equal(OperationalCursorStatus.Ok,
            OperationalReportCursor.Validate(token, Binding, Key, Now, Now.AddTicks(1)).Status);
    }

    [Fact]
    public void InvalidBindingPositionAndKeyDoNotIssueOrOpen()
    {
        Assert.Equal(OperationalCursorStatus.Rejected,
            OperationalReportCursor.Issue(Binding with { PageSize = 201 }, Position, Key).Status);
        Assert.Equal(OperationalCursorStatus.Rejected,
            OperationalReportCursor.Issue(Binding with { From = new DateOnly(2028, 3, 1) }, Position, Key).Status);
        Assert.Equal(OperationalCursorStatus.Rejected,
            OperationalReportCursor.Issue(Binding with { ActorScopeDigest = null! }, Position, Key).Status);
        Assert.Equal(OperationalCursorStatus.Rejected,
            OperationalReportCursor.Issue(Binding, Position with { PageNumber = 1 }, Key).Status);
        Assert.Equal(OperationalCursorStatus.Misconfigured,
            OperationalReportCursor.Issue(Binding, Position, new byte[31]).Status);
        Assert.Equal(OperationalCursorStatus.Misconfigured,
            OperationalReportCursor.Validate("x.y", Binding, new byte[31], Now, Now.AddMinutes(1)).Status);
    }
}
