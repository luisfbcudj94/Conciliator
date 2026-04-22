using System.Globalization;
using System.Text;
using MediatR;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;

namespace Conciliator.Application.Features.Export;

public record ExportMatchesQuery(
    string TenantId,
    string JobId,
    string Format,
    string? StatusFilter
) : IRequest<ExportResult>;

public class ExportResult
{
    public byte[] Content { get; init; } = [];
    public string ContentType { get; init; } = "text/csv";
    public string FileName { get; init; } = "export.csv";
}

public class ExportMatchesQueryHandler : IRequestHandler<ExportMatchesQuery, ExportResult>
{
    private const int StreamPageSize = 500;

    private readonly IMatchRepository _matchRepo;
    private readonly IJobRepository _jobRepo;

    public ExportMatchesQueryHandler(IMatchRepository matchRepo, IJobRepository jobRepo)
    {
        _matchRepo = matchRepo;
        _jobRepo = jobRepo;
    }

    public async Task<ExportResult> Handle(ExportMatchesQuery request, CancellationToken ct)
    {
        var job = await _jobRepo.GetAsync(request.TenantId, request.JobId, ct);

        var allMatches = new List<MatchRecord>();
        var page = 1;

        while (true)
        {
            var (items, _) = await _matchRepo.GetByJobIdAsync(
                request.JobId, request.StatusFilter, page, StreamPageSize, ct);

            if (items.Count == 0) break;
            allMatches.AddRange(items);
            if (items.Count < StreamPageSize) break;
            page++;
        }

        var csv = BuildCsv(allMatches);
        var statusSuffix = string.IsNullOrEmpty(request.StatusFilter) ? "all" : request.StatusFilter.ToLowerInvariant();
        var fileName = $"{job.SourceFileName}_{statusSuffix}_{DateTime.UtcNow:yyyyMMdd}.csv";

        return new ExportResult
        {
            Content = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(),
            ContentType = "text/csv; charset=utf-8",
            FileName = fileName,
        };
    }

    private static string BuildCsv(List<MatchRecord> matches)
    {
        if (matches.Count == 0)
            return "Status,Score,SourceRecordId,TargetRecordId\r\n";

        var sb = new StringBuilder(matches.Count * 256);

        // Collect all unique field names across source records
        var sourceFields = matches
            .Where(m => m.SourceRecord is not null)
            .SelectMany(m => m.SourceRecord.Keys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var targetFields = matches
            .Where(m => m.TargetRecord is not null)
            .SelectMany(m => m.TargetRecord!.Keys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Header
        sb.Append("Status,Score");
        foreach (var f in sourceFields) sb.Append($",Source_{CsvSafe(f)}");
        foreach (var f in targetFields) sb.Append($",Target_{CsvSafe(f)}");

        // Field match columns
        var fieldMatchNames = matches
            .Where(m => m.FieldMatches.Count > 0)
            .SelectMany(m => m.FieldMatches.Select(fm => fm.FieldName))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var f in fieldMatchNames) sb.Append($",Match_{CsvSafe(f)}");
        sb.Append("\r\n");

        // Rows
        foreach (var match in matches)
        {
            sb.Append(CsvSafe(match.Status.ToString()));
            sb.Append(',');
            sb.Append(match.Score.ToString("F2", CultureInfo.InvariantCulture));

            foreach (var f in sourceFields)
            {
                sb.Append(',');
                if (match.SourceRecord.TryGetValue(f, out var val))
                    sb.Append(CsvSafe(val?.ToString() ?? ""));
            }

            foreach (var f in targetFields)
            {
                sb.Append(',');
                if (match.TargetRecord?.TryGetValue(f, out var val) == true)
                    sb.Append(CsvSafe(val?.ToString() ?? ""));
            }

            foreach (var f in fieldMatchNames)
            {
                sb.Append(',');
                var fm = match.FieldMatches.FirstOrDefault(x =>
                    string.Equals(x.FieldName, f, StringComparison.OrdinalIgnoreCase));
                sb.Append(fm is not null ? (fm.IsMatch ? "MATCH" : "MISMATCH") : "");
            }

            sb.Append("\r\n");
        }

        return sb.ToString();
    }

    private static string CsvSafe(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}
