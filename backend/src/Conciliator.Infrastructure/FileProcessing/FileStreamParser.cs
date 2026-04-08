using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;
using ClosedXML.Excel;
using Microsoft.Extensions.Logging;
using Conciliator.Application.Interfaces;
using Conciliator.Domain.Entities;
using Conciliator.Domain.ValueObjects;

namespace Conciliator.Infrastructure.FileProcessing;

public class FileStreamParser : IFileStreamParser
{
    private readonly ILogger<FileStreamParser> _logger;

    public FileStreamParser(ILogger<FileStreamParser> logger)
    {
        _logger = logger;
    }

    public async Task<List<DataRecord>> ParseChunkAsync(Stream fileStream, string fileType, int startRow, int endRow, CancellationToken ct = default)
    {
        return fileType.ToLowerInvariant() switch
        {
            ".csv" or "csv" => await ParseCsvChunkAsync(fileStream, startRow, endRow, ct),
            ".xlsx" or "xlsx" or ".xls" or "xls" => ParseExcelChunk(fileStream, startRow, endRow),
            _ => throw new ArgumentException($"Unsupported file type: {fileType}")
        };
    }

    public async Task<(int RowCount, List<ColumnInfo> Columns)> GetMetadataAsync(Stream fileStream, string fileType, CancellationToken ct = default)
    {
        return fileType.ToLowerInvariant() switch
        {
            ".csv" or "csv" => await GetCsvMetadataAsync(fileStream, ct),
            ".xlsx" or "xlsx" or ".xls" or "xls" => GetExcelMetadata(fileStream),
            _ => throw new ArgumentException($"Unsupported file type: {fileType}")
        };
    }

    public async Task<List<DataRecord>> ParsePreviewAsync(Stream fileStream, string fileType, int maxRows = 100, CancellationToken ct = default)
    {
        return await ParseChunkAsync(fileStream, fileType, 0, maxRows, ct);
    }

    // --- CSV ---

    private static async Task<List<DataRecord>> ParseCsvChunkAsync(Stream stream, int startRow, int endRow, CancellationToken ct)
    {
        using var reader = new StreamReader(stream, leaveOpen: true);
        using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true,
            MissingFieldFound = null,
            BadDataFound = null,
        });

        await csv.ReadAsync();
        csv.ReadHeader();
        var headers = csv.HeaderRecord ?? [];

        var records = new List<DataRecord>();
        var rowIndex = 0;

        while (await csv.ReadAsync())
        {
            ct.ThrowIfCancellationRequested();

            if (rowIndex >= endRow) break;

            if (rowIndex >= startRow)
            {
                var record = new DataRecord { RowIndex = rowIndex };
                foreach (var header in headers)
                {
                    record.Fields[header] = csv.GetField(header);
                }
                records.Add(record);
            }

            rowIndex++;
        }

        return records;
    }

    private static async Task<(int RowCount, List<ColumnInfo> Columns)> GetCsvMetadataAsync(Stream stream, CancellationToken ct)
    {
        using var reader = new StreamReader(stream, leaveOpen: true);
        using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true,
            MissingFieldFound = null,
        });

        await csv.ReadAsync();
        csv.ReadHeader();
        var headers = csv.HeaderRecord ?? [];

        var sampleValues = new Dictionary<string, List<string>>();
        var nullCounts = new Dictionary<string, int>();
        foreach (var h in headers)
        {
            sampleValues[h] = [];
            nullCounts[h] = 0;
        }

        var rowCount = 0;
        while (await csv.ReadAsync())
        {
            ct.ThrowIfCancellationRequested();
            rowCount++;

            foreach (var h in headers)
            {
                var val = csv.GetField(h);
                if (string.IsNullOrEmpty(val))
                {
                    nullCounts[h]++;
                }
                else if (sampleValues[h].Count < 5)
                {
                    sampleValues[h].Add(val);
                }
            }
        }

        var columns = headers.Select(h => new ColumnInfo
        {
            Name = h,
            DetectedType = DetectType(sampleValues[h]),
            SampleValues = sampleValues[h],
            NullCount = nullCounts[h],
        }).ToList();

        return (rowCount, columns);
    }

    // --- Excel ---

    private static List<DataRecord> ParseExcelChunk(Stream stream, int startRow, int endRow)
    {
        using var workbook = new XLWorkbook(stream);
        var worksheet = workbook.Worksheets.First();
        var headerRow = worksheet.FirstRowUsed();
        if (headerRow is null) return [];

        var headers = headerRow.CellsUsed().Select(c => c.GetString()).ToList();
        var records = new List<DataRecord>();
        var dataRows = worksheet.RowsUsed().Skip(1).ToList();

        for (var i = startRow; i < Math.Min(endRow, dataRows.Count); i++)
        {
            var row = dataRows[i];
            var record = new DataRecord { RowIndex = i };
            for (var col = 0; col < headers.Count; col++)
            {
                record.Fields[headers[col]] = row.Cell(col + 1).Value.ToString();
            }
            records.Add(record);
        }

        return records;
    }

    private static (int RowCount, List<ColumnInfo> Columns) GetExcelMetadata(Stream stream)
    {
        using var workbook = new XLWorkbook(stream);
        var worksheet = workbook.Worksheets.First();
        var headerRow = worksheet.FirstRowUsed();
        if (headerRow is null) return (0, []);

        var headers = headerRow.CellsUsed().Select(c => c.GetString()).ToList();
        var dataRows = worksheet.RowsUsed().Skip(1).ToList();
        var rowCount = dataRows.Count;

        var columns = headers.Select((h, idx) =>
        {
            var samples = dataRows.Take(5)
                .Select(r => r.Cell(idx + 1).Value.ToString())
                .Where(v => !string.IsNullOrEmpty(v))
                .ToList();

            var nullCount = dataRows.Count(r => r.Cell(idx + 1).IsEmpty());

            return new ColumnInfo
            {
                Name = h,
                DetectedType = DetectType(samples),
                SampleValues = samples,
                NullCount = nullCount,
            };
        }).ToList();

        return (rowCount, columns);
    }

    // --- Type Detection ---

    private static DataType DetectType(List<string> samples)
    {
        if (samples.Count == 0) return DataType.String;

        var allNumbers = samples.All(s => decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out _));
        if (allNumbers) return DataType.Number;

        var allDates = samples.All(s => DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out _));
        if (allDates) return DataType.Date;

        var allBool = samples.All(s => bool.TryParse(s, out _));
        if (allBool) return DataType.Boolean;

        return DataType.String;
    }
}
