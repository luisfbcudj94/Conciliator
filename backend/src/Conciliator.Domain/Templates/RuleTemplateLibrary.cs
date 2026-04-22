using Conciliator.Domain.Entities;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Domain.Templates;

/// <summary>
/// Pre-built reconciliation rule templates for common industry use cases.
/// Templates are static and not stored in the database — they generate rules on demand.
/// </summary>
public static class RuleTemplateLibrary
{
    public static IReadOnlyList<RuleTemplate> GetAll() => Templates;

    public static RuleTemplate? GetById(string templateId) =>
        Templates.FirstOrDefault(t => string.Equals(t.Id, templateId, StringComparison.OrdinalIgnoreCase));

    public static List<ReconciliationRule> GenerateRules(string templateId, string tenantId)
    {
        var template = GetById(templateId)
            ?? throw new ArgumentException($"Template '{templateId}' not found.");

        return template.Rules
            .Select(r => new ReconciliationRule
            {
                TenantId = tenantId,
                Name = r.Name,
                SourceField = r.SourceField,
                TargetField = r.TargetField,
                MatchType = r.MatchType,
                Tolerance = r.Tolerance,
                Pattern = r.Pattern,
                Transformations = r.Transformations?.ToList() ?? [],
                Exclusions = [],
                Priority = r.Priority,
                IsActive = true,
                Purpose = r.Purpose,
            })
            .ToList();
    }

    private static readonly List<RuleTemplate> Templates =
    [
        new()
        {
            Id = "commission-reconciliation",
            Name = "Commission Reconciliation",
            Description = "Match affiliate commissions between CJ/Rakuten/ShareASale reports and your internal system.",
            Category = "E-commerce / Affiliate",
            Icon = "bi-cash-stack",
            Rules =
            [
                new() { Name = "Transaction ID (Key)", SourceField = "Transaction ID", TargetField = "TransactionId", MatchType = ValueObjects.MatchType.Exact, Priority = 1000, Purpose = "key" },
                new() { Name = "Commission Amount", SourceField = "Total Commission", TargetField = "PublisherCommission", MatchType = ValueObjects.MatchType.Numeric, Tolerance = 0.01m, Priority = 500, Purpose = "compare" },
            ],
        },
        new()
        {
            Id = "bank-reconciliation",
            Name = "Bank Reconciliation",
            Description = "Match bank statement transactions against your accounting ledger entries.",
            Category = "Finance / Accounting",
            Icon = "bi-bank",
            Rules =
            [
                new() { Name = "Reference Number (Key)", SourceField = "Reference", TargetField = "Reference", MatchType = ValueObjects.MatchType.Exact, Priority = 1000, Purpose = "key",
                    Transformations = [new() { Type = TransformationType.Trim }, new() { Type = TransformationType.UpperCase }] },
                new() { Name = "Amount", SourceField = "Amount", TargetField = "Amount", MatchType = ValueObjects.MatchType.Numeric, Tolerance = 0.01m, Priority = 500, Purpose = "compare" },
                new() { Name = "Date (±1 day)", SourceField = "Date", TargetField = "PostingDate", MatchType = ValueObjects.MatchType.Fuzzy, Tolerance = 0.9m, Priority = 400, Purpose = "compare" },
            ],
        },
        new()
        {
            Id = "ap-ar-reconciliation",
            Name = "AP/AR Reconciliation",
            Description = "Match accounts payable invoices against payment records or receipts.",
            Category = "Finance / Accounting",
            Icon = "bi-receipt",
            Rules =
            [
                new() { Name = "Invoice Number (Key)", SourceField = "InvoiceNumber", TargetField = "InvoiceNo", MatchType = ValueObjects.MatchType.Exact, Priority = 1000, Purpose = "key",
                    Transformations = [new() { Type = TransformationType.Trim }] },
                new() { Name = "Vendor Name", SourceField = "VendorName", TargetField = "Supplier", MatchType = ValueObjects.MatchType.Fuzzy, Tolerance = 0.85m, Priority = 600, Purpose = "compare" },
                new() { Name = "Invoice Amount", SourceField = "Amount", TargetField = "TotalAmount", MatchType = ValueObjects.MatchType.Numeric, Tolerance = 0.01m, Priority = 500, Purpose = "compare" },
            ],
        },
        new()
        {
            Id = "inventory-reconciliation",
            Name = "Inventory Count Reconciliation",
            Description = "Match physical inventory counts against system records (WMS, ERP).",
            Category = "Logistics / Supply Chain",
            Icon = "bi-box-seam",
            Rules =
            [
                new() { Name = "SKU (Key)", SourceField = "SKU", TargetField = "ItemCode", MatchType = ValueObjects.MatchType.Exact, Priority = 1000, Purpose = "key",
                    Transformations = [new() { Type = TransformationType.Trim }, new() { Type = TransformationType.UpperCase }] },
                new() { Name = "Location (Key)", SourceField = "Location", TargetField = "WarehouseCode", MatchType = ValueObjects.MatchType.Exact, Priority = 900, Purpose = "key" },
                new() { Name = "Quantity", SourceField = "PhysicalCount", TargetField = "SystemQty", MatchType = ValueObjects.MatchType.Numeric, Tolerance = 0, Priority = 500, Purpose = "compare" },
            ],
        },
        new()
        {
            Id = "payment-reconciliation",
            Name = "Payment Gateway Reconciliation",
            Description = "Match payment processor records (Stripe, PayPal, Adyen) against your internal transactions.",
            Category = "Fintech / Payments",
            Icon = "bi-credit-card",
            Rules =
            [
                new() { Name = "Payment ID (Key)", SourceField = "PaymentId", TargetField = "ExternalPaymentId", MatchType = ValueObjects.MatchType.Exact, Priority = 1000, Purpose = "key" },
                new() { Name = "Amount", SourceField = "Amount", TargetField = "ChargeAmount", MatchType = ValueObjects.MatchType.Numeric, Tolerance = 0.01m, Priority = 500, Purpose = "compare" },
                new() { Name = "Currency", SourceField = "Currency", TargetField = "CurrencyCode", MatchType = ValueObjects.MatchType.Exact, Priority = 400, Purpose = "compare",
                    Transformations = [new() { Type = TransformationType.UpperCase }] },
            ],
        },
        new()
        {
            Id = "insurance-claims",
            Name = "Insurance Claims Reconciliation",
            Description = "Match insurance claims against payment disbursements.",
            Category = "Insurance",
            Icon = "bi-shield-check",
            Rules =
            [
                new() { Name = "Claim Number (Key)", SourceField = "ClaimNumber", TargetField = "ClaimRef", MatchType = ValueObjects.MatchType.Exact, Priority = 1000, Purpose = "key",
                    Transformations = [new() { Type = TransformationType.Trim }] },
                new() { Name = "Policy Number", SourceField = "PolicyNumber", TargetField = "PolicyNo", MatchType = ValueObjects.MatchType.Exact, Priority = 800, Purpose = "key" },
                new() { Name = "Claim Amount", SourceField = "ClaimAmount", TargetField = "PaidAmount", MatchType = ValueObjects.MatchType.Numeric, Tolerance = 0.01m, Priority = 500, Purpose = "compare" },
            ],
        },
    ];
}

public class RuleTemplate
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Icon { get; init; } = "bi-file-earmark-ruled";
    public List<RuleTemplateRule> Rules { get; init; } = [];
}

public class RuleTemplateRule
{
    public string Name { get; init; } = string.Empty;
    public string SourceField { get; init; } = string.Empty;
    public string TargetField { get; init; } = string.Empty;
    public ValueObjects.MatchType MatchType { get; init; } = ValueObjects.MatchType.Exact;
    public decimal? Tolerance { get; init; }
    public string? Pattern { get; init; }
    public int Priority { get; init; }
    public string Purpose { get; init; } = "key";
    public List<TransformationConfig>? Transformations { get; init; }
}
