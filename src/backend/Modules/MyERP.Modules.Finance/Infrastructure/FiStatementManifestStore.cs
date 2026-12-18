using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.Finance.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;

namespace MyERP.Modules.Finance.Infrastructure;

/// <summary>
/// FI persistence for an already verified customer or supplier movement set. The caller owns the
/// SQL Snapshot transaction and must authorize every read before calling this store.
/// </summary>
internal sealed class FiStatementManifestStore(MyErpDbContext db)
{
    public async Task<FiStatementManifestRecord> SaveVerifiedAsync(
        FiStatementManifestRecord record, CancellationToken cancellationToken = default)
    {
        if (record.Id != 0 || FiStatementManifestCodec.Read(record).Status != FiStatementStatus.Ready)
            throw Incomplete();
        db.Set<FiStatementManifestRecord>().Add(record);
        await db.SaveChangesAsync(cancellationToken);
        return record;
    }

    public async Task<FiStatementResult> ReadAsync(long manifestId, long companyId,
        long partnerId, long actorId, string actorScopeDigest, DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var (_, result) = await ReadSavedAsync(manifestId, companyId, FiStatementPartnerKind.Customer, partnerId,
            actorId, actorScopeDigest, now, cancellationToken);
        return result;
    }

    public async Task<(FiStatementManifestRecord Record, FiStatementResult Result)> ReadSavedAsync(
        long manifestId, long companyId, FiStatementPartnerKind partnerKind, long partnerId, long actorId,
        string actorScopeDigest, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        if (manifestId <= 0 || companyId <= 0 || partnerId <= 0 || actorId <= 0
            || !Enum.IsDefined(partnerKind) || actorScopeDigest is null || actorScopeDigest.Length != 64 || now == default)
            throw InvalidManifest();
        var record = await db.Set<FiStatementManifestRecord>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == manifestId && x.CompanyId == companyId
                && x.PartnerKind == partnerKind && x.PartnerId == partnerId, cancellationToken);
        if (record is null || record.CreatedBy != actorId || now >= record.ExpiresAt
            || record.ActorScopeDigest.Length != actorScopeDigest.Length
            || !CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(record.ActorScopeDigest),
                Encoding.ASCII.GetBytes(actorScopeDigest))) throw InvalidManifest();
        var result = FiStatementManifestCodec.Read(record);
        if (result.Status != FiStatementStatus.Ready) throw Incomplete();
        return (record, result);
    }

    private static BusinessRuleException Incomplete() => new(
        "FI.STATEMENT.SOURCE_INCOMPLETE", "Saved statement evidence is incomplete.");
    private static ConflictException InvalidManifest() => new(
        "FI.STATEMENT.MANIFEST_INVALID", "Statement capture is unavailable.");
}
