using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using MyERP.Modules.System.Domain;
using MyERP.Shared.Errors;
using MyERP.Shared.Infrastructure.Persistence;
using MyERP.Shared.Numbering;
using MyERP.Shared.Security;
using MyERP.Shared.Time;

namespace MyERP.Modules.System.Application.Numbering;

/// <summary>
/// <see cref="INumberGenerator"/> 的 SYS 實作（REQ_F4118.28.5、ADR-021）。
/// 交易級應用鎖只序列化相同公司、規則與週期的取號；不同鍵不共用缺列範圍鎖。
/// 語句在 DbContext 目前的交易內執行，交易回滾即退回流水號。
/// </summary>
public sealed class NumberGenerator(MyErpDbContext db, IClock clock, ICurrentUser user) : INumberGenerator
{
    public const string NotConfigured = "SYS.NUMBER_RULE.NOT_CONFIGURED";
    public const string Inactive = "SYS.NUMBER_RULE.INACTIVE";

    private const string NextValueSql = """
        DECLARE @local_transaction bit = CASE WHEN @@TRANCOUNT = 0 THEN 1 ELSE 0 END;
        IF @local_transaction = 1 BEGIN TRANSACTION;
        BEGIN TRY
            DECLARE @lock_result int;
            DECLARE @lock_key nvarchar(255) = CONCAT(N'SYS.NUMSEQ:', @company_id, N':', @rule_id, N':', @period_key);
            DECLARE @lock_timeout int = @@LOCK_TIMEOUT;
            EXEC @lock_result = sys.sp_getapplock
                @Resource = @lock_key, @LockMode = 'Exclusive', @LockOwner = 'Transaction',
                @LockTimeout = @lock_timeout, @DbPrincipal = 'public';
            IF @lock_result < 0 THROW 51050, 'Number sequence lock could not be acquired.', 1;

            DECLARE @result TABLE (value bigint NOT NULL);
            UPDATE dbo.sys_number_sequence
                SET current_value = current_value + 1, updated_at = @now,
                    updated_by = @user_id, version = version + 1
                OUTPUT inserted.current_value INTO @result
                WHERE company_id = @company_id AND rule_id = @rule_id AND period_key = @period_key;
            IF @@ROWCOUNT = 0
            BEGIN
                INSERT dbo.sys_number_sequence
                    (company_id, rule_id, period_key, current_value, created_at, created_by, version)
                VALUES (@company_id, @rule_id, @period_key, 1, @now, @user_id, 1);
                SET @next = 1;
            END
            ELSE SELECT @next = value FROM @result;
            IF @local_transaction = 1 COMMIT TRANSACTION;
        END TRY
        BEGIN CATCH
            IF @local_transaction = 1 AND @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
            THROW;
        END CATCH;
        """;

    public async Task<string> NextAsync(string documentType, DateOnly documentDate, CancellationToken cancellationToken = default)
    {
        var type = NumberRule.NormalizeDocumentType(documentType);
        var companyId = db.CurrentCompanyId
            ?? throw new ForbiddenException("SYS.COMPANY.UNAVAILABLE", "An active company context is required.");
        var rule = await db.Set<NumberRule>().AsNoTracking().SingleOrDefaultAsync(r => r.DocumentType == type, cancellationToken)
            ?? throw new BusinessRuleException(NotConfigured, $"No number rule is configured for '{type}'.");
        if (!rule.IsActive)
            throw new BusinessRuleException(Inactive, $"The number rule for '{type}' is inactive.");

        var next = new SqlParameter("@next", SqlDbType.BigInt) { Direction = ParameterDirection.Output };
        await db.Database.ExecuteSqlRawAsync(NextValueSql,
            [
                new SqlParameter("@company_id", SqlDbType.BigInt) { Value = companyId },
                new SqlParameter("@rule_id", SqlDbType.BigInt) { Value = rule.Id },
                new SqlParameter("@period_key", SqlDbType.VarChar, 8) { Value = rule.PeriodKey(documentDate) },
                new SqlParameter("@now", SqlDbType.DateTime2) { Scale = 6, Value = clock.LocalNow },
                new SqlParameter("@user_id", SqlDbType.BigInt) { Value = user.UserId ?? MyERP.Shared.Security.SystemUser.Id },
                next,
            ],
            cancellationToken);
        return rule.Format(documentDate, (long)next.Value);
    }
}
