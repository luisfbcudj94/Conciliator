using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Conciliator.Domain.ValueObjects;
using Conciliator.Infrastructure.Auth;
using Conciliator.Infrastructure.Billing;

namespace Conciliator.Functions.Endpoints;

public class BillingEndpoints
{
    private readonly StripeBillingService _stripe;
    private readonly TenantContext _tenant;
    private readonly ILogger<BillingEndpoints> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public BillingEndpoints(StripeBillingService stripe, TenantContext tenant, ILogger<BillingEndpoints> logger)
    {
        _stripe = stripe;
        _tenant = tenant;
        _logger = logger;
    }

    /// <summary>
    /// Creates a Stripe Checkout session for plan subscription.
    /// Returns the checkout URL for the frontend to redirect to.
    /// </summary>
    [Function("CreateCheckout")]
    public async Task<HttpResponseData> CreateCheckout(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "billing/checkout")] HttpRequestData req)
    {
        var body = await JsonSerializer.DeserializeAsync<CheckoutRequest>(req.Body, JsonOptions);
        if (body is null)
        {
            var bad = req.CreateResponse(HttpStatusCode.BadRequest);
            await bad.WriteAsJsonAsync(new { message = "Invalid request" });
            return bad;
        }

        var successUrl = body.SuccessUrl ?? $"{req.Url.GetLeftPart(UriPartial.Authority)}/app/dashboard?billing=success";
        var cancelUrl = body.CancelUrl ?? $"{req.Url.GetLeftPart(UriPartial.Authority)}/app/dashboard?billing=cancel";

        var checkoutUrl = await _stripe.CreateCheckoutSessionAsync(
            _tenant.TenantId, body.Plan, successUrl, cancelUrl);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new { url = checkoutUrl });
        return response;
    }

    /// <summary>
    /// Creates a Stripe Customer Portal session for subscription management.
    /// </summary>
    [Function("CreateBillingPortal")]
    public async Task<HttpResponseData> CreateBillingPortal(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "billing/portal")] HttpRequestData req)
    {
        var returnUrl = $"{req.Url.GetLeftPart(UriPartial.Authority)}/app/settings";

        var portalUrl = await _stripe.CreatePortalSessionAsync(_tenant.TenantId, returnUrl);

        var response = req.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(new { url = portalUrl });
        return response;
    }

    /// <summary>
    /// Stripe webhook endpoint. This is called by Stripe for subscription events.
    /// Must be excluded from auth middleware (anonymous).
    /// </summary>
    [Function("StripeWebhook")]
    public async Task<HttpResponseData> StripeWebhook(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "billing/webhook")] HttpRequestData req)
    {
        var payload = await new StreamReader(req.Body).ReadToEndAsync();
        var signature = req.Headers.TryGetValues("Stripe-Signature", out var sigValues)
            ? sigValues.FirstOrDefault() ?? ""
            : "";

        _logger.LogInformation("Received Stripe webhook");

        await _stripe.HandleWebhookAsync(payload, signature);

        return req.CreateResponse(HttpStatusCode.OK);
    }
}

public class CheckoutRequest
{
    public PlanTier Plan { get; set; } = PlanTier.Pro;
    public string? SuccessUrl { get; set; }
    public string? CancelUrl { get; set; }
}
