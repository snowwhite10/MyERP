using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MyERP.Modules.Finance.Contracts;
using MyERP.Modules.Purchasing.Infrastructure;
using MyERP.Modules.Sales.Infrastructure;

namespace MyERP.IntegrationTests;

/// <summary>Passes FI invoice-number lookups on to the real SD / PUR ports and records each call (FI-SETLBL-002～005).</summary>
internal sealed class InvoiceNumberPortRecorder
{
    private readonly List<(long Company, long[] Ids)> calls = [];

    public (long Company, long[] Ids)[] Take()
    {
        lock (calls)
        {
            var taken = calls.ToArray();
            calls.Clear();
            return taken;
        }
    }

    public void Wrap(IServiceCollection services)
    {
        services.RemoveAll<IFinanceSalesInvoiceNumberSource>();
        services.AddScoped<IFinanceSalesInvoiceNumberSource>(provider =>
            new SalesPort(this, ActivatorUtilities.CreateInstance<SalesInvoiceNumberSource>(provider)));
        services.RemoveAll<IFinancePurchaseInvoiceNumberSource>();
        services.AddScoped<IFinancePurchaseInvoiceNumberSource>(provider =>
            new PurchasePort(this, ActivatorUtilities.CreateInstance<PurchaseInvoiceNumberSource>(provider)));
    }

    private void Record(long companyId, IReadOnlyCollection<long> ids)
    {
        lock (calls) calls.Add((companyId, [.. ids]));
    }

    private sealed class SalesPort(InvoiceNumberPortRecorder recorder, SalesInvoiceNumberSource inner)
        : IFinanceSalesInvoiceNumberSource
    {
        public Task<IReadOnlyDictionary<long, string>> GetInvoiceNumbersAsync(long companyId,
            IReadOnlyCollection<long> invoiceIds, CancellationToken cancellationToken = default)
        {
            recorder.Record(companyId, invoiceIds);
            return inner.GetInvoiceNumbersAsync(companyId, invoiceIds, cancellationToken);
        }
    }

    private sealed class PurchasePort(InvoiceNumberPortRecorder recorder, PurchaseInvoiceNumberSource inner)
        : IFinancePurchaseInvoiceNumberSource
    {
        public Task<IReadOnlyDictionary<long, string>> GetInvoiceNumbersAsync(long companyId,
            IReadOnlyCollection<long> invoiceIds, CancellationToken cancellationToken = default)
        {
            recorder.Record(companyId, invoiceIds);
            return inner.GetInvoiceNumbersAsync(companyId, invoiceIds, cancellationToken);
        }
    }
}
