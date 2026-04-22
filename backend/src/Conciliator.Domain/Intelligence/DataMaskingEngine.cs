using System.Text.RegularExpressions;

namespace Conciliator.Domain.Intelligence;

/// <summary>
/// Masks Personally Identifiable Information (PII) in reconciliation results.
/// Critical for GDPR, HIPAA, SOC2 compliance. Enterprise customers require this
/// before allowing non-admin users to view match results.
/// 
/// Detects and masks: emails, SSNs, credit card numbers, phone numbers, names in known fields.
/// </summary>
public static class DataMaskingEngine
{
    private static readonly Regex EmailPattern = new(@"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}", RegexOptions.Compiled);
    private static readonly Regex SsnPattern = new(@"\b\d{3}[-]?\d{2}[-]?\d{4}\b", RegexOptions.Compiled);
    private static readonly Regex CreditCardPattern = new(@"\b(?:\d{4}[-\s]?){3}\d{4}\b", RegexOptions.Compiled);
    private static readonly Regex PhonePattern = new(@"\b(?:\+?1[-.\s]?)?\(?\d{3}\)?[-.\s]?\d{3}[-.\s]?\d{4}\b", RegexOptions.Compiled);

    private static readonly HashSet<string> SensitiveFieldNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "email", "e-mail", "emailaddress", "email_address",
        "ssn", "social_security", "socialsecuritynumber",
        "creditcard", "credit_card", "cardnumber", "card_number",
        "phone", "phonenumber", "phone_number", "mobile", "telephone",
        "name", "firstname", "first_name", "lastname", "last_name", "fullname", "full_name",
        "address", "street", "streetaddress", "street_address",
        "dob", "dateofbirth", "date_of_birth", "birthdate",
        "memberid", "member_id", "member id (u1)", "tuid",
        "accountnumber", "account_number", "bankaccount",
        "passport", "passportnumber", "driverlicense",
    };

    /// <summary>
    /// Masks a complete record's values based on field name sensitivity and value patterns.
    /// </summary>
    public static Dictionary<string, object?> MaskRecord(Dictionary<string, object?> record, MaskingConfig config)
    {
        if (!config.Enabled) return record;

        var masked = new Dictionary<string, object?>(record.Count);

        foreach (var (key, value) in record)
        {
            if (value is null)
            {
                masked[key] = null;
                continue;
            }

            var strValue = value.ToString() ?? string.Empty;

            // Check if this field is explicitly in the masking exclusion list
            if (config.ExcludeFields.Contains(key))
            {
                masked[key] = value;
                continue;
            }

            // Check if field name suggests sensitive data
            var isSensitiveField = IsSensitiveFieldName(key) || config.AdditionalSensitiveFields.Contains(key);

            if (isSensitiveField)
            {
                masked[key] = MaskFieldValue(strValue, key);
            }
            else
            {
                // Auto-detect PII patterns in values
                masked[key] = config.AutoDetectPii ? MaskDetectedPii(strValue) : value;
            }
        }

        return masked;
    }

    /// <summary>Mask a list of match records in bulk.</summary>
    public static void MaskMatchRecords(List<Domain.Entities.MatchRecord> records, MaskingConfig config)
    {
        if (!config.Enabled) return;

        foreach (var record in records)
        {
            record.SourceRecord = MaskRecord(record.SourceRecord, config);
            if (record.TargetRecord is not null)
                record.TargetRecord = MaskRecord(record.TargetRecord, config);
        }
    }

    private static bool IsSensitiveFieldName(string fieldName)
    {
        var normalized = fieldName.Replace(" ", "").Replace("_", "").Replace("-", "");
        return SensitiveFieldNames.Any(s =>
            normalized.Contains(s, StringComparison.OrdinalIgnoreCase));
    }

    private static string MaskFieldValue(string value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;

        var lowerField = fieldName.ToLowerInvariant();

        // Email: show first char + domain
        if (lowerField.Contains("email") && value.Contains('@'))
        {
            var parts = value.Split('@');
            return parts[0].Length > 1
                ? $"{parts[0][0]}***@{parts[1]}"
                : $"***@{parts[1]}";
        }

        // SSN: show last 4
        if (lowerField.Contains("ssn") || lowerField.Contains("social"))
            return $"***-**-{value[^4..]}";

        // Phone: show last 4
        if (lowerField.Contains("phone") || lowerField.Contains("mobile") || lowerField.Contains("tel"))
        {
            var digits = new string(value.Where(char.IsDigit).ToArray());
            return digits.Length >= 4 ? $"***-***-{digits[^4..]}" : "***";
        }

        // Name: show first initial
        if (lowerField.Contains("name"))
            return value.Length > 1 ? $"{value[0]}***" : "***";

        // Default: show first 2 + last 2 chars
        if (value.Length > 6)
            return $"{value[..2]}{"".PadLeft(value.Length - 4, '*')}{value[^2..]}";

        return "***";
    }

    private static string MaskDetectedPii(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return value;

        var result = value;
        result = EmailPattern.Replace(result, m => $"{m.Value[0]}***@{m.Value.Split('@').Last()}");
        result = SsnPattern.Replace(result, "***-**-####");
        result = CreditCardPattern.Replace(result, m => $"****-****-****-{m.Value[^4..]}");
        result = PhonePattern.Replace(result, m =>
        {
            var digits = new string(m.Value.Where(char.IsDigit).ToArray());
            return digits.Length >= 4 ? $"***-***-{digits[^4..]}" : "***";
        });

        return result;
    }
}

public class MaskingConfig
{
    public bool Enabled { get; set; }
    public bool AutoDetectPii { get; set; } = true;
    public HashSet<string> ExcludeFields { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> AdditionalSensitiveFields { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
