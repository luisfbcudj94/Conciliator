using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Conciliator.Domain.Entities;

namespace Conciliator.Infrastructure.Notifications;

/// <summary>
/// Sends reconciliation notifications to Slack and Microsoft Teams channels.
/// Supports webhook-based integration (no OAuth needed — just paste a webhook URL).
/// 
/// Why this matters for revenue: Teams that get real-time Slack/Teams alerts
/// check results faster, build it into their workflow, and never churn.
/// </summary>
public sealed class ChatNotificationService
{
    private readonly HttpClient _http;
    private readonly ILogger<ChatNotificationService> _logger;

    public ChatNotificationService(ILogger<ChatNotificationService> logger)
    {
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        _logger = logger;
    }

    /// <summary>Send job completion/failure notification to configured chat channels.</summary>
    public async Task NotifyAsync(ReconciliationJob job, ChatIntegrationConfig config)
    {
        if (!config.IsActive) return;

        if (!string.IsNullOrEmpty(config.SlackWebhookUrl))
            await SendSlackAsync(job, config.SlackWebhookUrl);

        if (!string.IsNullOrEmpty(config.TeamsWebhookUrl))
            await SendTeamsAsync(job, config.TeamsWebhookUrl);
    }

    private async Task SendSlackAsync(ReconciliationJob job, string webhookUrl)
    {
        try
        {
            var total = job.MatchedCount + job.UnmatchedCount + job.PartialMatchCount;
            var matchRate = total > 0 ? Math.Round((double)(job.MatchedCount + job.PartialMatchCount) / total * 100, 1) : 0;
            var emoji = job.Status == Domain.ValueObjects.JobStatus.Completed ? ":white_check_mark:" : ":x:";
            var color = job.Status == Domain.ValueObjects.JobStatus.Completed
                ? (matchRate >= 95 ? "#10b981" : matchRate >= 80 ? "#f59e0b" : "#ef4444")
                : "#ef4444";

            var payload = new
            {
                attachments = new[]
                {
                    new
                    {
                        color,
                        blocks = new object[]
                        {
                            new { type = "header", text = new { type = "plain_text", text = $"{emoji} Reconciliation {job.Status}" } },
                            new { type = "section", fields = new[]
                            {
                                new { type = "mrkdwn", text = $"*Source:*\n{job.SourceFileName}" },
                                new { type = "mrkdwn", text = $"*Target:*\n{job.TargetFileName}" },
                                new { type = "mrkdwn", text = $"*Match Rate:*\n{matchRate}%" },
                                new { type = "mrkdwn", text = $"*Records:*\n{total:N0}" },
                                new { type = "mrkdwn", text = $"*Matched:*\n{job.MatchedCount:N0}" },
                                new { type = "mrkdwn", text = $"*Unmatched:*\n{job.UnmatchedCount:N0}" },
                            }},
                            new { type = "actions", elements = new[]
                            {
                                new { type = "button", text = new { type = "plain_text", text = "View Results" }, url = $"https://conciliator.app/app/reconciliation/{job.Id}" }
                            }},
                        }
                    }
                }
            };

            var json = JsonSerializer.Serialize(payload);
            var response = await _http.PostAsync(webhookUrl, new StringContent(json, Encoding.UTF8, "application/json"));
            _logger.LogInformation("Slack notification sent: {StatusCode}", (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send Slack notification");
        }
    }

    private async Task SendTeamsAsync(ReconciliationJob job, string webhookUrl)
    {
        try
        {
            var total = job.MatchedCount + job.UnmatchedCount + job.PartialMatchCount;
            var matchRate = total > 0 ? Math.Round((double)(job.MatchedCount + job.PartialMatchCount) / total * 100, 1) : 0;
            var themeColor = job.Status == Domain.ValueObjects.JobStatus.Completed ? "10b981" : "ef4444";

            var payload = new
            {
                type = "MessageCard",
                context = "http://schema.org/extensions",
                themeColor,
                summary = $"Reconciliation {job.Status}",
                sections = new[]
                {
                    new
                    {
                        activityTitle = $"Reconciliation {job.Status}",
                        activitySubtitle = $"{job.SourceFileName} vs {job.TargetFileName}",
                        facts = new[]
                        {
                            new { name = "Match Rate", value = $"{matchRate}%" },
                            new { name = "Total Records", value = $"{total:N0}" },
                            new { name = "Exact Matches", value = $"{job.MatchedCount:N0}" },
                            new { name = "Unmatched", value = $"{job.UnmatchedCount:N0}" },
                            new { name = "Partial", value = $"{job.PartialMatchCount:N0}" },
                        },
                        markdown = true,
                    }
                },
                potentialAction = new[]
                {
                    new
                    {
                        type = "OpenUri",
                        name = "View Results",
                        targets = new[] { new { os = "default", uri = $"https://conciliator.app/app/reconciliation/{job.Id}" } }
                    }
                }
            };

            var json = JsonSerializer.Serialize(payload);
            var response = await _http.PostAsync(webhookUrl, new StringContent(json, Encoding.UTF8, "application/json"));
            _logger.LogInformation("Teams notification sent: {StatusCode}", (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to send Teams notification");
        }
    }
}

/// <summary>
/// Stored per tenant in the "tenants" container alongside other config.
/// </summary>
public class ChatIntegrationConfig
{
    public string? SlackWebhookUrl { get; set; }
    public string? TeamsWebhookUrl { get; set; }
    public bool IsActive { get; set; }
    public bool NotifyOnComplete { get; set; } = true;
    public bool NotifyOnFailure { get; set; } = true;
    public double? MatchRateAlertThreshold { get; set; }
}
