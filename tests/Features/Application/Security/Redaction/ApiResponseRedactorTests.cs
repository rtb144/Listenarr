/*
 * Listenarr - Audiobook Management System
 * Copyright (C) 2024-2026 Listenarr Contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Affero General Public License as published
 * by the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 */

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
}
