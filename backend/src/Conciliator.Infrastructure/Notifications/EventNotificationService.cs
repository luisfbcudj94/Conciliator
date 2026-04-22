using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;

namespace Conciliator.Infrastructure.Notifications;

/// <summary>
/// Dispatches webhook HTTP POST callbacks and email notifications when reconciliation events occur.
/// Called by the ReconciliationProcessor after job completion/failure.
/// </summary>
public sealed class EventNotificationService
{
    private readonly ILogger<EventNotificationService> _logger;
    private readonly string? _sendGridApiKey;
    private readonly string _fromEmail;
    private readonly HttpClient _http;

    public EventNotificationService(IConfiguration config, ILogger<EventNotificationService> logger)
    {
        _logger = logger;
        _sendGridApiKey = config["SendGrid:ApiKey"];
        _fromEmail = config["SendGrid:FromEmail"] ?? "notifications@conciliator.app";
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
    }

    /// <summary>Fire webhooks + email for a completed/failed job.</summary>
    public async Task NotifyJobEventAsync(
        ReconciliationJob job,
        List<WebhookConfig> webhooks,
        NotificationPreferences? prefs)
    {
        var eventType = job.Status == Domain.ValueObjects.JobStatus.Completed
            ? WebhookConfig.EventTypes.JobCompleted
            : WebhookConfig.EventTypes.JobFailed;

        var payload = new
        {
            @event = eventType,
            jobId = job.Id,
            tenantId = job.TenantId,
            status = job.Status.ToString(),
            sourceFile = job.SourceFileName,
            targetFile = job.TargetFileName,
            matchedCount = job.MatchedCount,
            unmatchedCount = job.UnmatchedCount,
            partialMatchCount = job.PartialMatchCount,
            totalRecords = job.TotalSourceRecords,
            matchRate = job.TotalSourceRecords > 0
                ? Math.Round((double)(job.MatchedCount + job.PartialMatchCount) / job.TotalSourceRecords * 100, 1)
                : 0,
            processingTimeMs = job.ProcessingTimeMs,
            completedAt = job.CompletedAt,
            error = job.Error,
        };

        // Dispatch webhooks
        var activeWebhooks = webhooks
            .Where(w => w.IsActive && w.Events.Contains(eventType))
            .ToList();

        foreach (var wh in activeWebhooks)
        {
            await DispatchWebhookAsync(wh, payload);
        }

        // Dispatch email
        if (prefs is not null)
        {
            var shouldEmail = eventType == WebhookConfig.EventTypes.JobCompleted
                ? prefs.EmailOnJobComplete
                : prefs.EmailOnJobFailed;

            if (shouldEmail && prefs.NotificationEmails.Count > 0)
            {
                await SendJobEmailAsync(prefs.NotificationEmails, job, payload.matchRate);
            }

            // Match rate threshold alert
            if (prefs.MatchRateThreshold.HasValue
                && payload.matchRate < prefs.MatchRateThreshold.Value
                && eventType == WebhookConfig.EventTypes.JobCompleted)
            {
                await SendThresholdAlertAsync(prefs.NotificationEmails, job, payload.matchRate, prefs.MatchRateThreshold.Value);

                // Also fire webhook for threshold alert
                var alertWebhooks = webhooks
                    .Where(w => w.IsActive && w.Events.Contains(WebhookConfig.EventTypes.MatchRateAlert))
                    .ToList();

                foreach (var wh in alertWebhooks)
                {
                    await DispatchWebhookAsync(wh, new
                    {
                        @event = WebhookConfig.EventTypes.MatchRateAlert,
                        jobId = job.Id,
                        tenantId = job.TenantId,
                        matchRate = payload.matchRate,
                        threshold = prefs.MatchRateThreshold.Value,
                        message = $"Match rate {payload.matchRate}% is below threshold {prefs.MatchRateThreshold.Value}%",
                    });
                }
            }
        }
    }

    private async Task DispatchWebhookAsync(WebhookConfig webhook, object payload)
    {
        try
        {
            var json = JsonSerializer.Serialize(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            // Add HMAC signature if secret is configured
            if (!string.IsNullOrEmpty(webhook.Secret))
            {
                var signature = ComputeHmacSha256(json, webhook.Secret);
                content.Headers.Add("X-Conciliator-Signature", $"sha256={signature}");
            }

            content.Headers.Add("X-Conciliator-Event", payload.GetType().GetProperty("event")?.GetValue(payload)?.ToString() ?? "unknown");

            var response = await _http.PostAsync(webhook.Url, content);

            _logger.LogInformation(
                "Webhook dispatched to {Url}: {StatusCode}",
                webhook.Url, (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to dispatch webhook to {Url}", webhook.Url);
        }
    }

    private async Task SendJobEmailAsync(List<string> recipients, ReconciliationJob job, double matchRate)
    {
        if (string.IsNullOrEmpty(_sendGridApiKey))
        {
            _logger.LogInformation("SendGrid not configured — skipping email for job {JobId}", job.Id);
            return;
        }

        var subject = job.Status == Domain.ValueObjects.JobStatus.Completed
            ? $"[Conciliator] Reconciliation Complete — {matchRate}% Match Rate"
            : $"[Conciliator] Reconciliation Failed — {job.SourceFileName}";

        var body = job.Status == Domain.ValueObjects.JobStatus.Completed
            ? $"""
              <h2>Reconciliation Complete</h2>
              <p><strong>Source:</strong> {job.SourceFileName}<br/>
              <strong>Target:</strong> {job.TargetFileName}</p>
              <table style="border-collapse:collapse;">
                <tr><td style="padding:4px 12px;">Match Rate</td><td style="padding:4px 12px;font-weight:bold;">{matchRate}%</td></tr>
                <tr><td style="padding:4px 12px;">Exact Matches</td><td style="padding:4px 12px;color:green;">{job.MatchedCount:N0}</td></tr>
                <tr><td style="padding:4px 12px;">Partial</td><td style="padding:4px 12px;color:orange;">{job.PartialMatchCount:N0}</td></tr>
                <tr><td style="padding:4px 12px;">Unmatched</td><td style="padding:4px 12px;color:red;">{job.UnmatchedCount:N0}</td></tr>
              </table>
              <p><a href="https://conciliator.app/app/reconciliation/{job.Id}">View Results →</a></p>
              """
            : $"""
              <h2>Reconciliation Failed</h2>
              <p><strong>Source:</strong> {job.SourceFileName}<br/>
              <strong>Error:</strong> {job.Error}</p>
              """;

        foreach (var email in recipients)
        {
            await SendEmailAsync(email, subject, body);
        }
    }

    private async Task SendThresholdAlertAsync(List<string> recipients, ReconciliationJob job, double matchRate, double threshold)
    {
        if (string.IsNullOrEmpty(_sendGridApiKey)) return;

        var subject = $"[Conciliator] ⚠️ Match Rate Alert — {matchRate}% (below {threshold}%)";
        var body = $"""
            <h2>Match Rate Below Threshold</h2>
            <p>The reconciliation for <strong>{job.SourceFileName}</strong> completed with a match rate of 
            <strong style="color:red;">{matchRate}%</strong>, which is below your configured threshold of {threshold}%.</p>
            <p><a href="https://conciliator.app/app/reconciliation/{job.Id}">Review Results →</a></p>
            """;

        foreach (var email in recipients)
        {
            await SendEmailAsync(email, subject, body);
        }
    }

    private async Task SendEmailAsync(string to, string subject, string htmlBody)
    {
        try
        {
            var payload = JsonSerializer.Serialize(new
            {
                personalizations = new[] { new { to = new[] { new { email = to } } } },
                from = new { email = _fromEmail, name = "Conciliator" },
                subject,
                content = new[] { new { type = "text/html", value = htmlBody } },
            });

            var request = new HttpRequestMessage(HttpMethod.Post, "https://api.sendgrid.com/v3/mail/send")
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json"),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _sendGridApiKey);

            var response = await _http.SendAsync(request);
            _logger.LogInformation("Email sent to {To}: {StatusCode}", to, (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send email to {To}", to);
        }
    }

    private static string ComputeHmacSha256(string message, string secret)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var messageBytes = Encoding.UTF8.GetBytes(message);
        using var hmac = new HMACSHA256(keyBytes);
        var hash = hmac.ComputeHash(messageBytes);
        return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
    }
}
