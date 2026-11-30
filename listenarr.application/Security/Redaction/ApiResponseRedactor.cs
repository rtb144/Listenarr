/*
 * Listenarr - Audiobook Management System
 * Copyright (C) 2024-2026 Listenarr Contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Affero General Public License as published
 * by the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
 * GNU Affero General Public License for more details.
 *
 * You should have received a copy of the GNU Affero General Public License
 * along with this program. If not, see <https://www.gnu.org/licenses/>.
 */
using System.Text.Json;

namespace Listenarr.Application.Security.Redaction;

public static class ApiResponseRedactor
{
    public const string RedactedValue = "REDACTED";

    public static bool IsRedactedSentinel(string? value)
        => string.Equals(value, RedactedValue, StringComparison.Ordinal);

    public static bool IsUnchangedSecret(string? value)
        => string.IsNullOrWhiteSpace(value) || IsRedactedSentinel(value);

    public static ApiConfiguration RedactApiConfiguration(ApiConfiguration config)
    {
        var clone = Clone(config);
        if (!string.IsNullOrWhiteSpace(clone.ApiKey))
        {
            clone.ApiKey = RedactedValue;
        }

        clone.Headers = RedactStringDictionary(clone.Headers);
        clone.Parameters = RedactStringDictionary(clone.Parameters);
        return clone;
    }

    public static DownloadClientConfiguration RedactDownloadClientConfiguration(DownloadClientConfiguration config)
    {
        var clone = Clone(config);

        if (!string.IsNullOrWhiteSpace(clone.Username))
        {
            clone.Username = RedactedValue;
        }

        if (!string.IsNullOrWhiteSpace(clone.Password))
        {
            clone.Password = RedactedValue;
        }

        clone.Settings = RedactObjectDictionary(clone.Settings);
        return clone;
    }

    public static ApplicationSettings RedactApplicationSettings(ApplicationSettings settings)
    {
        var clone = Clone(settings);
        clone.AdminUsername = null;
        clone.AdminPassword = null;

        if (!string.IsNullOrWhiteSpace(clone.WebhookUrl))
        {
            clone.WebhookUrl = RedactedValue;
        }

        if (!string.IsNullOrWhiteSpace(clone.DiscordBotToken))
        {
            clone.DiscordBotToken = RedactedValue;
        }

        if (!string.IsNullOrWhiteSpace(clone.ProwlarrApiKeyEncrypted))
        {
            clone.ProwlarrApiKeyEncrypted = RedactedValue;
        }

        if (clone.Webhooks != null)
        {
            foreach (var webhook in clone.Webhooks.Where(w => !string.IsNullOrWhiteSpace(w.Url)))
            {
                webhook.Url = RedactedValue;
            }
        }

        return clone;
    }

    public static StartupConfig RedactStartupConfig(StartupConfig config, bool redactApiKey = true)
    {
        var clone = Clone(config);
        if (redactApiKey && !string.IsNullOrWhiteSpace(clone.ApiKey))
        {
            clone.ApiKey = RedactedValue;
        }

        if (!string.IsNullOrWhiteSpace(clone.SslCertPassword))
        {
            clone.SslCertPassword = RedactedValue;
        }

        return clone;
    }

    public static Indexer RedactIndexer(Indexer indexer)
    {
        var clone = Clone(indexer);
        if (!string.IsNullOrWhiteSpace(clone.ApiKey))
        {
            clone.ApiKey = RedactedValue;
        }

        if (!string.IsNullOrWhiteSpace(clone.AdditionalSettings))
        {
            clone.AdditionalSettings = RedactJsonSettings(clone.AdditionalSettings);
        }

        return clone;
    }

    /// <summary>
    /// Merge incoming AdditionalSettings JSON with existing DB values, preserving
    /// real secrets when the incoming payload contains "REDACTED" placeholders.
    /// </summary>
    public static string? MergeAdditionalSettings(
        string? existingJson,
        string? incomingJson,
        bool preserveEmptySensitiveSecrets = false)
    {
        // Fully redacted or empty → preserve existing
        if (string.IsNullOrWhiteSpace(incomingJson) || incomingJson == RedactedValue)
            return existingJson;

        if (string.IsNullOrWhiteSpace(existingJson))
            return incomingJson;

        try
        {
            using var incomingDoc = JsonDocument.Parse(incomingJson);
            if (incomingDoc.RootElement.ValueKind != JsonValueKind.Object)
                return incomingJson;

            // Quick scan: any values are "REDACTED" (or empty sensitive secrets on TestDraft)?
            bool hasRedacted = incomingDoc.RootElement.EnumerateObject().Any(prop =>
                prop.Value.ValueKind == JsonValueKind.String &&
                IsUnchangedSecretValue(prop.Name, prop.Value.GetString(), preserveEmptySensitiveSecrets));

            if (!hasRedacted)
                return incomingJson;

            // Merge: use incoming values except where they're unchanged secrets — keep existing for those
            using var existingDoc = JsonDocument.Parse(existingJson);
            if (existingDoc.RootElement.ValueKind != JsonValueKind.Object)
                return incomingJson;

            using var ms = new System.IO.MemoryStream();
            using (var writer = new System.Text.Json.Utf8JsonWriter(ms))
            {
                writer.WriteStartObject();
                foreach (var prop in incomingDoc.RootElement.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.String &&
                        IsUnchangedSecretValue(prop.Name, prop.Value.GetString(), preserveEmptySensitiveSecrets) &&
                        existingDoc.RootElement.TryGetProperty(prop.Name, out var existingValue))
                    {
                        writer.WritePropertyName(prop.Name);
                        existingValue.WriteTo(writer);
                    }
                    else
                    {
                        writer.WritePropertyName(prop.Name);
                        prop.Value.WriteTo(writer);
                    }
                }
                writer.WriteEndObject();
            }
            return System.Text.Encoding.UTF8.GetString(ms.ToArray());
        }
        catch (JsonException)
        {
            return incomingJson;
        }
    }

    /// <summary>
    /// True when Update would keep a stored sensitive value because the incoming
    /// payload used a keep-sentinel (omitted blob or per-property REDACTED), not
    /// because a newly typed value happens to equal the stored secret.
    /// </summary>
    public static bool MergeWouldPreserveStoredSecrets(string? existingJson, string? incomingJson)
        => GetPreservedSecretNames(existingJson, incomingJson).Count > 0;

    /// <summary>
    /// Labels of stored sensitive fields kept because the incoming payload used a
    /// keep-sentinel (omitted/empty/whole-string REDACTED, or a per-property REDACTED
    /// value). Re-typing the same secret is not a sentinel and is not listed.
    /// </summary>
    public static IReadOnlyList<string> GetPreservedSecretNames(string? existingJson, string? incomingJson)
    {
        var stored = CollectSensitiveSecrets(existingJson);
        if (stored.Count == 0)
        {
            return Array.Empty<string>();
        }

        if (string.IsNullOrWhiteSpace(incomingJson) || incomingJson == RedactedValue)
        {
            return stored.Select(secret => secret.Label).Distinct(StringComparer.Ordinal).ToArray();
        }

        try
        {
            using var incomingDoc = JsonDocument.Parse(incomingJson);
            if (incomingDoc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Array.Empty<string>();
            }

            using var existingDoc = JsonDocument.Parse(existingJson!);
            if (existingDoc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Array.Empty<string>();
            }

            var names = new List<string>();
            foreach (var prop in incomingDoc.RootElement.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.String
                    || !IsUnchangedSecretValue(prop.Name, prop.Value.GetString(), preserveEmptySensitiveSecrets: false)
                    || !existingDoc.RootElement.TryGetProperty(prop.Name, out var existingValue))
                {
                    continue;
                }

                CollectPreservedSecretNamesFromRestored(prop.Name, existingValue, names);
            }

            return names.Distinct(StringComparer.Ordinal).ToArray();
        }
        catch (JsonException)
        {
            return Array.Empty<string>();
        }
    }

    /// <summary>
    /// Walk the JSON value the merger copies back for a REDACTED property.
    /// Sensitivity on <paramref name="propertyName"/> is inherited by nested
    /// objects and arrays, including string array items.
    /// </summary>
    private static void CollectPreservedSecretNamesFromRestored(
        string propertyName,
        JsonElement restored,
        List<string> names)
    {
        var nested = new List<(string Label, string Value)>();
        CollectSensitiveSecrets(
            restored,
            nested,
            inheritSensitive: IsSensitiveKey(propertyName),
            inheritKey: propertyName);
        foreach (var secret in nested)
        {
            names.Add(secret.Label);
        }
    }

    private static List<(string Label, string Value)> CollectSensitiveSecrets(string? json)
    {
        var results = new List<(string Label, string Value)>();
        if (string.IsNullOrWhiteSpace(json) || json == RedactedValue)
        {
            return results;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            CollectSensitiveSecrets(doc.RootElement, results, inheritSensitive: false, inheritKey: null);
        }
        catch (JsonException)
        {
            // Non-JSON blobs are not treated as structured secrets.
        }

        return results;
    }

    private static void CollectSensitiveSecrets(
        JsonElement element,
        List<(string Label, string Value)> results,
        bool inheritSensitive,
        string? inheritKey)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            TryAddSensitiveString(inheritKey, element.GetString(), inheritSensitive, results);
            return;
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in element.EnumerateObject())
            {
                var childSensitive = inheritSensitive || IsSensitiveKey(prop.Name);
                var childKey = IsSensitiveKey(prop.Name) ? prop.Name : inheritKey ?? prop.Name;
                if (prop.Value.ValueKind == JsonValueKind.String)
                {
                    TryAddSensitiveString(childKey, prop.Value.GetString(), childSensitive, results);
                }
                else if (prop.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                {
                    CollectSensitiveSecrets(prop.Value, results, childSensitive, childKey);
                }
            }

            return;
        }

        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                CollectSensitiveSecrets(item, results, inheritSensitive, inheritKey);
            }
        }
    }

    private static void TryAddSensitiveString(
        string? key,
        string? value,
        bool sensitive,
        List<(string Label, string Value)> results)
    {
        if (!sensitive
            || string.IsNullOrWhiteSpace(key)
            || string.IsNullOrWhiteSpace(value)
            || IsRedactedSentinel(value))
        {
            return;
        }

        results.Add((SecretLabel(key), value));
    }

    private static string SecretLabel(string key)
    {
        var k = key.Trim().ToLowerInvariant();
        if (k.Contains("mam", StringComparison.Ordinal)) return "mam_id";
        if (k.Contains("cookie", StringComparison.Ordinal)) return "cookie";
        if (k.Contains("token", StringComparison.Ordinal)) return "token";
        if (k.Contains("password", StringComparison.Ordinal)) return "password";
        if (k.Contains("apikey", StringComparison.Ordinal) || k.Contains("api_key", StringComparison.Ordinal))
            return "API key";
        if (k.Contains("authorization", StringComparison.Ordinal)) return "authorization";
        if (k.Contains("secret", StringComparison.Ordinal)) return "secret";
        return key;
    }

    public static object ToDownloadClientSummaryResponse(DownloadClientConfiguration config)
    {
        return new
        {
            config.Id,
            config.Name,
            config.Type,
            config.Host,
            config.Port,
            config.Username,
            config.UseSSL,
            config.IsEnabled,
            config.RemoveCompletedDownloads,
            Settings = config.Settings,
            config.CreatedAt
        };
    }

    public static object ToDownloadClientDetailResponse(DownloadClientConfiguration config)
    {
        return new
        {
            config.Id,
            config.Name,
            config.Type,
            config.Host,
            config.Port,
            config.Username,
            config.UseSSL,
            config.IsEnabled,
            config.RemoveCompletedDownloads,
            Settings = config.Settings,
            config.CreatedAt
        };
    }

    private static string RedactJsonSettings(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return RedactedValue;

            using var ms = new System.IO.MemoryStream();
            using (var writer = new System.Text.Json.Utf8JsonWriter(ms))
            {
                writer.WriteStartObject();
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    if (IsSensitiveKey(prop.Name) &&
                        prop.Value.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(prop.Value.GetString()))
                    {
                        writer.WriteString(prop.Name, RedactedValue);
                    }
                    else
                    {
                        writer.WritePropertyName(prop.Name);
                        prop.Value.WriteTo(writer);
                    }
                }
                writer.WriteEndObject();
            }
            return System.Text.Encoding.UTF8.GetString(ms.ToArray());
        }
        catch (JsonException)
        {
            return RedactedValue;
        }
    }

    private static Dictionary<string, string> RedactStringDictionary(Dictionary<string, string>? input)
    {
        if (input == null) return new Dictionary<string, string>();
        var clone = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in input)
        {
            clone[kvp.Key] = IsSensitiveKey(kvp.Key) && !string.IsNullOrWhiteSpace(kvp.Value)
                ? RedactedValue
                : kvp.Value;
        }
        return clone;
    }

    private static Dictionary<string, object> RedactObjectDictionary(Dictionary<string, object>? input)
    {
        if (input == null) return new Dictionary<string, object>();
        var clone = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in input)
        {
            if (IsSensitiveKey(kvp.Key))
            {
                clone[kvp.Key] = RedactedValue;
                continue;
            }

            clone[kvp.Key] = kvp.Value;
        }
        return clone;
    }

    private static bool IsUnchangedSecretValue(string key, string? value, bool preserveEmptySensitiveSecrets)
        => string.Equals(value, RedactedValue, StringComparison.Ordinal)
           || (preserveEmptySensitiveSecrets && IsSensitiveKey(key) && string.IsNullOrWhiteSpace(value));

    private static bool IsSensitiveKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return false;
        var k = key.Trim().ToLowerInvariant();
        return k.Contains("apikey")
               || k.Contains("api_key")
               || k.Contains("token")
               || k.Contains("secret")
               || k.Contains("password")
               || k.Contains("mam")
               || k.Contains("cookie")
               || k.Contains("authorization");
    }

    private static T Clone<T>(T value)
    {
        if (value == null) throw new ArgumentNullException(nameof(value));
        var json = JsonSerializer.Serialize(value);
        return JsonSerializer.Deserialize<T>(json) ?? throw new InvalidOperationException($"Failed to clone {typeof(T).Name}");
    }
}
