using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Jellyfin.Plugin.RatingsRecs.Ratings;

/// <summary>
/// CSV export/import of ratings (RFC 4180: comma separator, double-quote escaping, CRLF lines).
/// </summary>
public static class RatingsCsv
{
    /// <summary>
    /// The most data rows accepted in one import.
    /// </summary>
    public const int MaxRows = 20_000;

    /// <summary>
    /// The most invalid lines reported before the parser stops.
    /// </summary>
    public const int MaxErrors = 1_000;

    private const int MaxEchoed = 80;

    /// <summary>
    /// The exported columns, in order.
    /// </summary>
    public static readonly IReadOnlyList<string> Columns =
        ["itemId", "itemType", "value", "source", "createdUtc", "updatedUtc", "seriesId", "name", "year", "imdbId", "tmdbId", "tvdbId"];

    private static readonly string[] AcceptedTypes = ["Movie", "Series", "Season"];

    private static readonly string[] IsoDates =
        ["yyyy-MM-dd'T'HH:mm:ssK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd"];

    private static readonly char[] FormulaStart = ['=', '+', '-', '@', '\t', '\r'];

    /// <summary>
    /// Writes rows to CSV text.
    /// </summary>
    /// <param name="rows">The rows.</param>
    /// <returns>The CSV text.</returns>
    public static string Write(IEnumerable<RatingCsvRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var sb = new StringBuilder();
        sb.Append(string.Join(',', Columns)).Append("\r\n");
        foreach (var row in rows)
        {
            var e = row.Entry;
            var fields = new[]
            {
                e.ItemId == Guid.Empty ? string.Empty : e.ItemId.ToString("D", CultureInfo.InvariantCulture),
                e.ItemType,
                e.Value.ToString(CultureInfo.InvariantCulture),
                e.Source,
                FormatDate(e.CreatedUtc),
                FormatDate(e.UpdatedUtc),
                e.SeriesId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty,
                Neutralise(row.Name),
                row.Year?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                Neutralise(row.ImdbId),
                Neutralise(row.TmdbId),
                Neutralise(row.TvdbId),
            };
            sb.Append(string.Join(',', fields.Select(Quote))).Append("\r\n");
        }

        return sb.ToString();
    }

    /// <summary>
    /// Parses CSV text. Columns are matched by header name (any order, case-insensitive).
    /// Invalid lines are reported and skipped.
    /// </summary>
    /// <param name="text">The CSV text: comma or semicolon separated (taken from the header), CRLF, LF or CR line ends.</param>
    /// <param name="nowUtc">The current time: later dates are limited to it (default: the system clock).</param>
    /// <returns>Rows and errors.</returns>
    public static CsvParseResult Parse(string text, DateTime? nowUtc = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        var now = nowUtc ?? DateTime.UtcNow;
        var rows = new List<RatingCsvRow>();
        var errors = new List<CsvError>();
        text = text.TrimStart('﻿');
        var headerEnd = text.IndexOfAny(['\r', '\n']);
        var headerLine = headerEnd < 0 ? text : text[..headerEnd];
        var separator = !headerLine.Contains(',', StringComparison.Ordinal) && headerLine.Contains(';', StringComparison.Ordinal) ? ';' : ',';
        using var records = ReadRecords(text, separator).GetEnumerator();
        if (!records.MoveNext())
        {
            errors.Add(new CsvError(1, "Empty file."));
            return new CsvParseResult(rows, errors);
        }

        var first = records.Current;
        var header = first.Fields.Select(f => f.Trim()).ToList();
        int Col(string name) => header.FindIndex(h => string.Equals(h, name, StringComparison.OrdinalIgnoreCase));
        int iId = Col("itemId"), iType = Col("itemType"), iValue = Col("value"), iSource = Col("source"),
            iCreated = Col("createdUtc"), iUpdated = Col("updatedUtc"), iSeries = Col("seriesId"), iName = Col("name"),
            iYear = Col("year"), iImdb = Col("imdbId"), iTmdb = Col("tmdbId"), iTvdb = Col("tvdbId");

        if (iType < 0 || iValue < 0 || (iId < 0 && iName < 0))
        {
            errors.Add(new CsvError(first.Line, "Missing required columns: itemType, value and itemId or name."));
            return new CsvParseResult(rows, errors);
        }

        var count = 0;
        while (records.MoveNext())
        {
            var record = records.Current;
            if (record.Unclosed)
            {
                // Everything after the quote would end up in one field: refuse it instead of losing the lines silently.
                errors.Add(new CsvError(record.Line, "A quote opened on this line is never closed: this line and the rest of the file were not read."));
                break;
            }

            if (record.Fields.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            // Bounded work inside the HTTP request: refuse huge files instead of importing a part of them.
            if (++count > MaxRows)
            {
                rows.Clear();
                errors.Add(new CsvError(record.Line, string.Create(CultureInfo.InvariantCulture, $"Too many rows: at most {MaxRows} per import. Split the file.")));
                break;
            }

            string Get(int index) => index >= 0 && index < record.Fields.Count ? record.Fields[index].Trim() : string.Empty;

            var error = TryBuildRow(Get, now, iId, iType, iValue, iSource, iCreated, iUpdated, iSeries, iName, iYear, iImdb, iTmdb, iTvdb, out var row);
            if (error is null)
            {
                rows.Add(row!);
            }
            else
            {
                errors.Add(new CsvError(record.Line, error));
                if (errors.Count >= MaxErrors)
                {
                    errors.Add(new CsvError(record.Line, "Too many invalid lines: the rest of the file was not read."));
                    break;
                }
            }
        }

        return new CsvParseResult(rows, errors);
    }

    /// <summary>
    /// Shortens a value echoed back in a message.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>At most <see cref="MaxEchoed"/> characters.</returns>
    public static string Echo(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value.Length <= MaxEchoed ? value : value[..MaxEchoed] + "…";
    }

    private static string? TryBuildRow(
        Func<int, string> get,
        DateTime now,
        int iId,
        int iType,
        int iValue,
        int iSource,
        int iCreated,
        int iUpdated,
        int iSeries,
        int iName,
        int iYear,
        int iImdb,
        int iTmdb,
        int iTvdb,
        out RatingCsvRow? row)
    {
        row = null;
        var idText = get(iId);
        var itemId = Guid.Empty;
        if (idText.Length > 0 && !Guid.TryParse(idText, out itemId))
        {
            return "Invalid itemId '" + Echo(idText) + "'.";
        }

        var name = Restore(get(iName));
        if (itemId == Guid.Empty && name.Length == 0)
        {
            return "Either itemId or name is required.";
        }

        var type = AcceptedTypes.FirstOrDefault(t => string.Equals(t, get(iType), StringComparison.OrdinalIgnoreCase));
        if (type is null)
        {
            return "Invalid itemType '" + Echo(get(iType)) + "' (Movie, Series or Season).";
        }

        if (!int.TryParse(get(iValue), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) || !RatingLevels.IsValid(value))
        {
            return "Invalid value '" + Echo(get(iValue)) + "' (-3, -1, 1 or 3).";
        }

        var sourceText = get(iSource);
        var source = sourceText.Length == 0 ? RatingSources.Explicit : sourceText.ToLowerInvariant();
        if (source is not (RatingSources.Explicit or RatingSources.Implicit))
        {
            return "Invalid source '" + Echo(sourceText) + "'.";
        }

        if (!TryParseDate(get(iCreated), now, out var created) || !TryParseDate(get(iUpdated), now, out var updated))
        {
            return "Invalid date (use ISO 8601 UTC, e.g. 2026-01-31T20:00:00Z).";
        }

        var seriesText = get(iSeries);
        Guid? seriesId = null;
        if (seriesText.Length > 0)
        {
            if (!Guid.TryParse(seriesText, out var parsedSeries))
            {
                return "Invalid seriesId '" + Echo(seriesText) + "'.";
            }

            seriesId = parsedSeries;
        }

        int? year = null;
        if (get(iYear).Length > 0)
        {
            if (!int.TryParse(get(iYear), NumberStyles.None, CultureInfo.InvariantCulture, out var parsedYear))
            {
                return "Invalid year '" + Echo(get(iYear)) + "'.";
            }

            year = parsedYear;
        }

        row = new RatingCsvRow
        {
            Entry = new RatingEntry
            {
                ItemId = itemId,
                ItemType = type,
                Value = value,
                Source = source,
                CreatedUtc = created ?? updated ?? DateTime.MinValue,
                UpdatedUtc = updated ?? created ?? DateTime.MinValue,
                SeriesId = seriesId,
            },
            Name = name.Length == 0 ? null : name,
            Year = year,
            ImdbId = NullIfEmpty(Restore(get(iImdb))),
            TmdbId = NullIfEmpty(Restore(get(iTmdb))),
            TvdbId = NullIfEmpty(Restore(get(iTvdb))),
        };
        return null;
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    // docs/REVIEW.md API-5: metadata text starting like a formula is prefixed with ' so spreadsheets show it as text.
    private static string Neutralise(string? value)
        => string.IsNullOrEmpty(value) ? string.Empty : FormulaStart.Contains(value[0]) ? "'" + value : value;

    private static string Restore(string value)
        => value.Length > 1 && value[0] == '\'' && FormulaStart.Contains(value[1]) ? value[1..] : value;

    private static bool TryParseDate(string text, DateTime now, out DateTime? value)
    {
        value = null;
        if (text.Length == 0)
        {
            return true;
        }

        // ISO 8601 only: "1/2/2026" means different days in different countries. A future date would win every later merge.
        if (DateTime.TryParseExact(text, IsoDates, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed))
        {
            parsed = DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
            value = parsed > now ? now : parsed;
            return true;
        }

        return false;
    }

    private static string FormatDate(DateTime value)
        => value == DateTime.MinValue ? string.Empty : DateTime.SpecifyKind(value, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    private static string Quote(string field)
    {
        if (field.IndexOfAny([',', '"', '\r', '\n']) < 0 && !field.StartsWith('\''))
        {
            return field;
        }

        return "\"" + field.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }

    private static IEnumerable<CsvRecord> ReadRecords(string text, char separator)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var line = 1;
        var recordLine = 1;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    if (c == '\n')
                    {
                        line++;
                    }

                    field.Append(c);
                }

                continue;
            }

            if (c == separator)
            {
                fields.Add(field.ToString());
                field.Clear();
                continue;
            }

            switch (c)
            {
                case '"':
                    inQuotes = true;
                    break;
                case '\r' when i + 1 < text.Length && text[i + 1] == '\n':
                    break;
                case '\r':
                case '\n':
                    fields.Add(field.ToString());
                    field.Clear();
                    yield return new CsvRecord(recordLine, fields);
                    fields = new List<string>();
                    line++;
                    recordLine = line;
                    break;
                default:
                    field.Append(c);
                    break;
            }
        }

        if (field.Length > 0 || fields.Count > 0 || inQuotes)
        {
            fields.Add(field.ToString());
            yield return new CsvRecord(recordLine, fields, inQuotes);
        }
    }

    private sealed record CsvRecord(int Line, List<string> Fields, bool Unclosed = false);
}
