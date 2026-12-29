using Microsoft.EntityFrameworkCore;

namespace ProjectFlow.Infrastructure.Services;

/// <summary>Reads tenant settings (key → value) with a fallback when the key is not set.</summary>
public class SettingsService(ProjectFlowDbContext db)
{
    public async Task<string> GetAsync(Guid? tenantId, string key, string fallback, CancellationToken ct = default)
    {
        if (tenantId is null) return fallback;
        var value = await db.SystemSettings.AsNoTracking()
            .Where(s => s.Key == key).Select(s => s.Value).FirstOrDefaultAsync(ct);
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    /// <summary>Default settings shown in the settings screen (key → default value).</summary>
    public static readonly (string Key, string Label, string Fallback)[] Defaults =
    [
        ("Numbering.PurchaseOrder", "Purchase order prefix", "PO"),
        ("Numbering.WorkOrder", "Work order prefix", "WO"),
        ("Numbering.Requisition", "Requisition prefix", "PR"),
        ("Numbering.Rfq", "RFQ prefix", "RFQ"),
        ("Numbering.Grn", "Goods receipt prefix", "GRN"),
        ("Numbering.Inspection", "Inspection prefix", "QI"),
        ("Numbering.Ncr", "NCR prefix", "NCR"),
        ("Numbering.Invoice", "Invoice prefix", "INV"),
        ("General.DefaultCurrency", "Default currency", "INR"),
        ("General.FiscalYearStartMonth", "Fiscal year start month (1-12)", "4"),
        ("General.PaymentTermsDays", "Default payment terms (days)", "30")
    ];
}
