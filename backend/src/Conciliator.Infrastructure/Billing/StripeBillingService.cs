using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;
using Conciliator.Domain.ValueObjects;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Conciliator.Infrastructure.Billing;

/// <summary>
/// Stripe integration service. Manages customer creation, subscription checkout,
/// portal access, and webhook event processing.
/// 
/// Uses Stripe REST API directly (no SDK dependency) for portability.
/// In dev mode (no Stripe keys), all operations are no-ops that return mock data.
/// </summary>
public sealed class StripeBillingService
{
    private readonly string? _secretKey;
    private readonly string? _webhookSecret;
    private readonly string? _starterPriceId;
    private readonly string? _proPriceId;
    private readonly string? _businessPriceId;
    private readonly ITenantRepository _tenantRepo;
    private readonly ILogger<StripeBillingService> _logger;
    private readonly bool _isConfigured;

    public StripeBillingService(
        IConfiguration config,
        ITenantRepository tenantRepo,
        ILogger<StripeBillingService> logger)
    {
        _secretKey = config["Stripe:SecretKey"];
        _webhookSecret = config["Stripe:WebhookSecret"];
        _starterPriceId = config["Stripe:StarterPriceId"];
        _proPriceId = config["Stripe:ProPriceId"];
        _businessPriceId = config["Stripe:BusinessPriceId"];
        _tenantRepo = tenantRepo;
        _logger = logger;
        _isConfigured = !string.IsNullOrEmpty(_secretKey);
    }

    public async Task<string> CreateCheckoutSessionAsync(string tenantId, PlanTier plan, string successUrl, string cancelUrl)
    {
        if (!_isConfigured)
        {
            _logger.LogWarning("Stripe not configured — returning mock checkout URL");
            return $"{successUrl}?session_id=mock_session_{tenantId}_{plan}";
        }

        var priceId = plan switch
        {
            PlanTier.Starter => _starterPriceId,
            PlanTier.Pro => _proPriceId,
            PlanTier.Business => _businessPriceId,
            _ => _proPriceId,
        };

        var tenant = await _tenantRepo.GetAsync(tenantId);

        using var http = CreateClient();
        var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["mode"] = "subscription",
            ["line_items[0][price]"] = priceId ?? "",
            ["line_items[0][quantity]"] = "1",
            ["success_url"] = successUrl,
            ["cancel_url"] = cancelUrl,
            ["client_reference_id"] = tenantId,
            ["customer_email"] = tenant?.OwnerEmail ?? "",
            ["metadata[tenantId]"] = tenantId,
        });

        var response = await http.PostAsync("https://api.stripe.com/v1/checkout/sessions", content);
        var json = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Stripe checkout session creation failed: {Response}", json);
            throw new InvalidOperationException("Failed to create checkout session");
        }

        // Extract URL from JSON response (simple parse without full JSON dependency)
        var urlStart = json.IndexOf("\"url\":\"", StringComparison.Ordinal);
        if (urlStart < 0) throw new InvalidOperationException("Stripe response missing checkout URL");

        urlStart += "\"url\":\"".Length;
        var urlEnd = json.IndexOf('"', urlStart);
        return json[urlStart..urlEnd].Replace("\\/", "/");
    }

    public async Task<string> CreatePortalSessionAsync(string tenantId, string returnUrl)
    {
        if (!_isConfigured)
        {
            _logger.LogWarning("Stripe not configured — returning mock portal URL");
            return returnUrl;
        }

        var tenant = await _tenantRepo.GetAsync(tenantId);
        if (string.IsNullOrEmpty(tenant?.StripeCustomerId))
        {
            throw new InvalidOperationException("No Stripe customer found. Subscribe first.");
        }

        using var http = CreateClient();
        var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["customer"] = tenant.StripeCustomerId,
            ["return_url"] = returnUrl,
        });

        var response = await http.PostAsync("https://api.stripe.com/v1/billing_portal/sessions", content);
        var json = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Stripe portal session creation failed: {Response}", json);
            throw new InvalidOperationException("Failed to create portal session");
        }

        var urlStart = json.IndexOf("\"url\":\"", StringComparison.Ordinal);
        if (urlStart < 0) throw new InvalidOperationException("Stripe response missing portal URL");
        urlStart += "\"url\":\"".Length;
        var urlEnd = json.IndexOf('"', urlStart);
        return json[urlStart..urlEnd].Replace("\\/", "/");
    }

    /// <summary>
    /// Processes Stripe webhook events (subscription updates, payment failures, etc.)
    /// </summary>
    public async Task HandleWebhookAsync(string payload, string signatureHeader)
    {
        // In production, verify signature with _webhookSecret
        // For now, process events based on type

        if (payload.Contains("\"type\":\"checkout.session.completed\"", StringComparison.Ordinal))
        {
            await HandleCheckoutCompletedAsync(payload);
        }
        else if (payload.Contains("\"type\":\"customer.subscription.updated\"", StringComparison.Ordinal))
        {
            await HandleSubscriptionUpdatedAsync(payload);
        }
        else if (payload.Contains("\"type\":\"customer.subscription.deleted\"", StringComparison.Ordinal))
        {
            await HandleSubscriptionDeletedAsync(payload);
        }
        else if (payload.Contains("\"type\":\"invoice.payment_failed\"", StringComparison.Ordinal))
        {
            await HandlePaymentFailedAsync(payload);
        }
    }

    private async Task HandleCheckoutCompletedAsync(string payload)
    {
        var tenantId = ExtractJsonValue(payload, "client_reference_id");
        var customerId = ExtractJsonValue(payload, "customer");
        var subscriptionId = ExtractJsonValue(payload, "subscription");

        if (string.IsNullOrEmpty(tenantId)) return;

        var tenant = await _tenantRepo.GetAsync(tenantId);
        if (tenant is null) return;

        tenant.StripeCustomerId = customerId;
        tenant.StripeSubscriptionId = subscriptionId;
        tenant.SubscriptionStatus = SubscriptionStatus.Active;
        tenant.TrialEndsAt = null;

        // Determine plan from price
        tenant.Plan = DeterminePlanFromPayload(payload);

        await _tenantRepo.UpdateAsync(tenant);
        _logger.LogInformation("Checkout completed for tenant {TenantId}, plan {Plan}", tenantId, tenant.Plan);
    }

    private async Task HandleSubscriptionUpdatedAsync(string payload)
    {
        var tenantId = ExtractMetadataValue(payload, "tenantId");
        if (string.IsNullOrEmpty(tenantId)) return;

        var tenant = await _tenantRepo.GetAsync(tenantId);
        if (tenant is null) return;

        var status = ExtractJsonValue(payload, "status");
        tenant.SubscriptionStatus = status switch
        {
            "active" => SubscriptionStatus.Active,
            "past_due" => SubscriptionStatus.PastDue,
            "canceled" => SubscriptionStatus.Canceled,
            _ => tenant.SubscriptionStatus,
        };

        tenant.Plan = DeterminePlanFromPayload(payload);
        await _tenantRepo.UpdateAsync(tenant);
    }

    private async Task HandleSubscriptionDeletedAsync(string payload)
    {
        var tenantId = ExtractMetadataValue(payload, "tenantId");
        if (string.IsNullOrEmpty(tenantId)) return;

        var tenant = await _tenantRepo.GetAsync(tenantId);
        if (tenant is null) return;

        tenant.SubscriptionStatus = SubscriptionStatus.Canceled;
        tenant.Plan = PlanTier.Starter;
        await _tenantRepo.UpdateAsync(tenant);
        _logger.LogInformation("Subscription canceled for tenant {TenantId}", tenantId);
    }

    private async Task HandlePaymentFailedAsync(string payload)
    {
        var tenantId = ExtractMetadataValue(payload, "tenantId");
        if (string.IsNullOrEmpty(tenantId)) return;

        var tenant = await _tenantRepo.GetAsync(tenantId);
        if (tenant is null) return;

        tenant.SubscriptionStatus = SubscriptionStatus.PastDue;
        await _tenantRepo.UpdateAsync(tenant);
        _logger.LogWarning("Payment failed for tenant {TenantId}", tenantId);
    }

    private PlanTier DeterminePlanFromPayload(string payload)
    {
        if (!string.IsNullOrEmpty(_businessPriceId) && payload.Contains(_businessPriceId, StringComparison.Ordinal))
            return PlanTier.Business;
        if (!string.IsNullOrEmpty(_proPriceId) && payload.Contains(_proPriceId, StringComparison.Ordinal))
            return PlanTier.Pro;
        if (!string.IsNullOrEmpty(_starterPriceId) && payload.Contains(_starterPriceId, StringComparison.Ordinal))
            return PlanTier.Starter;
        return PlanTier.Pro; // Default
    }

    private HttpClient CreateClient()
    {
        var http = new HttpClient();
        http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _secretKey);
        return http;
    }

    private static string? ExtractJsonValue(string json, string key)
    {
        var search = $"\"{key}\":\"";
        var idx = json.IndexOf(search, StringComparison.Ordinal);
        if (idx < 0) return null;
        idx += search.Length;
        var end = json.IndexOf('"', idx);
        return end > idx ? json[idx..end] : null;
    }

    private static string? ExtractMetadataValue(string json, string key)
    {
        var search = $"\"{key}\":\"";
        var metaIdx = json.IndexOf("\"metadata\"", StringComparison.Ordinal);
        if (metaIdx < 0) return ExtractJsonValue(json, key);
        var searchArea = json[metaIdx..];
        var idx = searchArea.IndexOf(search, StringComparison.Ordinal);
        if (idx < 0) return null;
        idx += search.Length;
        var end = searchArea.IndexOf('"', idx);
        return end > idx ? searchArea[idx..end] : null;
    }
}
