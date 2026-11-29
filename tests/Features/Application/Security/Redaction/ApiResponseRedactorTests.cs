/*
 * Listenarr - Audiobook Management System
 * Copyright (C) 2024-2026 Listenarr Contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Affero General Public License as published
 * by the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 */

using System.Text.Json;
using Listenarr.Tests.Common;

namespace Listenarr.Tests.Features.Application.Security.Redaction;

[Trait("Name", "ApiResponseRedactorTests")]
[Trait("Category", "ApiResponseRedactor")]
public sealed class ApiResponseRedactorTests : BaseTests
{
    [Fact]
    public void MergeAdditionalSettings_RedactedMamId_PreservesStoredSecretAndIncomingOptions()
    {
        var existing = """{"mam_id":"stored-mam-id","mam_options":{"filter":"Freeleech"}}""";
        var incoming = """{"mam_id":"REDACTED","mam_options":{"filter":"VIP"}}""";

        var merged = ApiResponseRedactor.MergeAdditionalSettings(existing, incoming);

        Assert.Contains("\"mam_id\":\"stored-mam-id\"", merged);
        Assert.Contains("\"filter\":\"VIP\"", merged);
        Assert.DoesNotContain(ApiResponseRedactor.RedactedValue, merged);
    }

    [Fact]
    public void MergeAdditionalSettings_EmptyMamIdOnUpdate_ClearsStoredSecret()
    {
        var existing = """{"mam_id":"stored-mam-id"}""";
        var incoming = """{"mam_id":""}""";

        var merged = ApiResponseRedactor.MergeAdditionalSettings(existing, incoming);

        Assert.Equal(incoming, merged);
        Assert.DoesNotContain("stored-mam-id", merged);
    }

    [Fact]
    public void MergeAdditionalSettings_EmptyMamIdOnDraft_PreservesStoredSecret()
    {
        var existing = """{"mam_id":"stored-mam-id","mam_options":{"filter":"Freeleech"}}""";
        var incoming = """{"mam_id":"","mam_options":{"filter":"VIP"}}""";

        var merged = ApiResponseRedactor.MergeAdditionalSettings(
            existing,
            incoming,
            preserveEmptySensitiveSecrets: true);

        Assert.Contains("\"mam_id\":\"stored-mam-id\"", merged);
        Assert.Contains("\"filter\":\"VIP\"", merged);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("REDACTED")]
    public void MergeWouldPreserveStoredSecrets_OmittedIncoming_IsTrue(string? incoming)
    {
        Assert.True(ApiResponseRedactor.MergeWouldPreserveStoredSecrets(
            """{"mam_id":"stored-mam-id"}""",
            incoming));
    }

    [Fact]
    public void MergeWouldPreserveStoredSecrets_EmptyMamIdField_IsFalse()
    {
        Assert.False(ApiResponseRedactor.MergeWouldPreserveStoredSecrets(
            """{"mam_id":"stored-mam-id"}""",
            """{"mam_id":""}"""));
    }

    [Theory]
    [InlineData("""{"mam_id":"stored-mam-id"}""", null)]
    [InlineData("""{"mam_id":"stored-mam-id"}""", "")]
    [InlineData("""{"mam_id":"stored-mam-id"}""", "REDACTED")]
    [InlineData("""{"mam_id":"stored-mam-id"}""", """{"mam_id":"REDACTED"}""")]
    [InlineData("""{"mam_id":"stored-mam-id"}""", """{"mam_id":""}""")]
    [InlineData("""{"outer":{"token":"stored-token"}}""", null)]
    [InlineData("""{"outer":{"token":"stored-token"}}""", """{"outer":{"token":"REDACTED"}}""")]
    [InlineData("""{"Cookie":"stored-cookie"}""", """{"cookie":"REDACTED"}""")]
    [InlineData("""{"Cookie":"stored-cookie"}""", null)]
    [InlineData("""{"mam_id":"stored-mam-id"}""", "[]")]
    [InlineData("""{"mam_id":"stored-mam-id"}""", "123")]
    [InlineData("not-json", """{"mam_id":"REDACTED"}""")]
    public void MergeWouldPreserveStoredSecrets_AgreesWithMergeOutput(string? existing, string? incoming)
    {
        var merged = ApiResponseRedactor.MergeAdditionalSettings(existing, incoming);
        var storedValues = SensitiveValues(existing);
        var mergedValues = SensitiveValues(merged);
        var mergeKeptAStoredSecret = storedValues.Overlaps(mergedValues);

        Assert.Equal(mergeKeptAStoredSecret, ApiResponseRedactor.MergeWouldPreserveStoredSecrets(existing, incoming));
    }

    [Fact]
    public void GetPreservedSecretNames_OmittedIncoming_NamesNestedToken()
    {
        var names = ApiResponseRedactor.GetPreservedSecretNames(
            """{"outer":{"token":"stored-token"}}""",
            incomingJson: null);

        Assert.Contains("token", names);
        Assert.True(ApiResponseRedactor.MergeWouldPreserveStoredSecrets(
            """{"outer":{"token":"stored-token"}}""",
            incomingJson: null));
    }

    [Fact]
    public void GetPreservedSecretNames_CaseVariantCookieKey_AgreesWithMerge()
    {
        const string existing = """{"Cookie":"stored-cookie"}""";
        const string incoming = """{"cookie":"REDACTED"}""";
        var merged = ApiResponseRedactor.MergeAdditionalSettings(existing, incoming);

        Assert.DoesNotContain("stored-cookie", merged);
        Assert.False(ApiResponseRedactor.MergeWouldPreserveStoredSecrets(existing, incoming));
        Assert.Empty(ApiResponseRedactor.GetPreservedSecretNames(existing, incoming));
    }

    [Fact]
    public void GetPreservedSecretNames_CookieField_UsesCookieLabel()
    {
        var names = ApiResponseRedactor.GetPreservedSecretNames(
            """{"cookie":"stored-cookie"}""",
            """{"cookie":"REDACTED"}""");

        Assert.Equal(["cookie"], names);
    }

    [Theory]
    [InlineData("""{"mam_id":"stored-mam-id"}""", """{"mam_id":"stored-mam-id"}""")]
    [InlineData("""{"cookie":"stored-cookie"}""", """{"cookie":"stored-cookie"}""")]
    [InlineData("""{"token":"stored-token"}""", """{"token":"stored-token"}""")]
    public void GetPreservedSecretNames_RetypedSameSecret_IsNotAKeepSentinel(
        string existing,
        string incoming)
    {
        Assert.Empty(ApiResponseRedactor.GetPreservedSecretNames(existing, incoming));
        Assert.False(ApiResponseRedactor.MergeWouldPreserveStoredSecrets(existing, incoming));
    }

    [Fact]
    public void GetPreservedSecretNames_RedactedNestedObject_FindsToken()
    {
        var names = ApiResponseRedactor.GetPreservedSecretNames(
            """{"outer":{"token":"stored-token"}}""",
            """{"outer":"REDACTED"}""");

        Assert.Equal(["token"], names);
        Assert.True(ApiResponseRedactor.MergeWouldPreserveStoredSecrets(
            """{"outer":{"token":"stored-token"}}""",
            """{"outer":"REDACTED"}"""));
    }

    [Fact]
    public void GetPreservedSecretNames_RedactedArray_FindsToken()
    {
        var names = ApiResponseRedactor.GetPreservedSecretNames(
            """{"items":[{"token":"stored-token"}]}""",
            """{"items":"REDACTED"}""");

        Assert.Contains("token", names);
        Assert.True(ApiResponseRedactor.MergeWouldPreserveStoredSecrets(
            """{"items":[{"token":"stored-token"}]}""",
            """{"items":"REDACTED"}"""));
    }

    [Fact]
    public void GetPreservedSecretNames_RedactedNestedObject_FindsCaseVariantCookie()
    {
        var names = ApiResponseRedactor.GetPreservedSecretNames(
            """{"outer":{"Cookie":"stored-cookie"}}""",
            """{"outer":"REDACTED"}""");

        Assert.Equal(["cookie"], names);
    }

    [Fact]
    public void GetPreservedSecretNames_RedactedNonSecretNestedObject_IsEmpty()
    {
        Assert.Empty(ApiResponseRedactor.GetPreservedSecretNames(
            """{"outer":{"filter":"VIP"}}""",
            """{"outer":"REDACTED"}"""));
        Assert.False(ApiResponseRedactor.MergeWouldPreserveStoredSecrets(
            """{"outer":{"filter":"VIP"}}""",
            """{"outer":"REDACTED"}"""));
    }

    [Fact]
    public void GetPreservedSecretNames_RedactedSensitiveNamedObject_FindsNestedLeaf()
    {
        const string existing = """{"cookies":{"session":"abc123"}}""";
        const string incoming = """{"cookies":"REDACTED"}""";

        Assert.Equal(["cookie"], ApiResponseRedactor.GetPreservedSecretNames(existing, incoming));
        Assert.True(ApiResponseRedactor.MergeWouldPreserveStoredSecrets(existing, incoming));
    }

    [Fact]
    public void GetPreservedSecretNames_RedactedSensitiveNamedArray_FindsStringItems()
    {
        const string existing = """{"tokens":["a","b"]}""";
        const string incoming = """{"tokens":"REDACTED"}""";

        Assert.Equal(["token"], ApiResponseRedactor.GetPreservedSecretNames(existing, incoming));
        Assert.True(ApiResponseRedactor.MergeWouldPreserveStoredSecrets(existing, incoming));
    }

    private static HashSet<string> SensitiveValues(string? json)
    {
        var values = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json) || json == ApiResponseRedactor.RedactedValue)
        {
            return values;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            Collect(doc.RootElement, values);
        }
        catch (JsonException)
        {
            // Ignore unstructured blobs.
        }

        return values;
    }

    private static void Collect(JsonElement element, HashSet<string> values)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in element.EnumerateObject())
            {
                var key = prop.Name.Trim().ToLowerInvariant();
                var sensitive = key.Contains("apikey", StringComparison.Ordinal)
                                || key.Contains("api_key", StringComparison.Ordinal)
                                || key.Contains("token", StringComparison.Ordinal)
                                || key.Contains("secret", StringComparison.Ordinal)
                                || key.Contains("password", StringComparison.Ordinal)
                                || key.Contains("mam", StringComparison.Ordinal)
                                || key.Contains("cookie", StringComparison.Ordinal)
                                || key.Contains("authorization", StringComparison.Ordinal);
                if (sensitive
                    && prop.Value.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(prop.Value.GetString())
                    && prop.Value.GetString() != ApiResponseRedactor.RedactedValue)
                {
                    values.Add(prop.Value.GetString()!);
                }
                else if (prop.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                {
                    Collect(prop.Value, values);
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                Collect(item, values);
            }
        }
    }
}
