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

namespace Listenarr.Tests.Features.Api.Features.Prowlarr;

[Trait("Name", "ProwlarrImportUrlPlannerTests")]
[Trait("Category", "ProwlarrIndexerImport")]
public sealed class ProwlarrImportUrlPlannerTests : BaseTests
{
    [Fact]
    public void TryGetBaseUrlFromIndexerApiUri_DoesNotDoubleEncodePath()
    {
        var uri = new Uri("http://192.168.1.10:9696/prowlarr%20app/api/v1/indexer");

        var parsed = ProwlarrImportUrlPlanner.TryGetBaseUrlFromIndexerApiUri(uri, out var baseUrl);

        Assert.True(parsed);
        Assert.Equal("http://192.168.1.10:9696/prowlarr%20app", baseUrl);
        Assert.DoesNotContain("%2520", baseUrl, StringComparison.Ordinal);
    }

    [Fact]
    public void TryGetBaseUrlFromIndexerApiUri_PreservesPercent25WithoutDoubleDecoding()
    {
        var uri = new Uri("http://192.168.1.10:9696/prowlarr%25app/api/v1/indexer");

        var parsed = ProwlarrImportUrlPlanner.TryGetBaseUrlFromIndexerApiUri(uri, out var baseUrl);

        Assert.True(parsed);
        Assert.Equal("http://192.168.1.10:9696/prowlarr%25app", baseUrl);
        Assert.DoesNotContain("%2525", baseUrl, StringComparison.Ordinal);
    }

    [Fact]
    public void TryGetBaseUrlFromIndexerApiUri_StripsUserInfo()
    {
        var uri = new Uri("http://user:pass@192.168.1.10:9696/prowlarr/api/v1/indexer");

        var parsed = ProwlarrImportUrlPlanner.TryGetBaseUrlFromIndexerApiUri(uri, out var baseUrl);

        Assert.True(parsed);
        Assert.Equal("http://192.168.1.10:9696/prowlarr", baseUrl);
        Assert.DoesNotContain("user", baseUrl, StringComparison.Ordinal);
        Assert.DoesNotContain("pass", baseUrl, StringComparison.Ordinal);
    }

    [Fact]
    public void ResolveIndexerApiBaseUrl_WhenFinalPathIsNotIndexerApi_UsesTypedBase()
    {
        var resolved = ProwlarrImportUrlPlanner.ResolveIndexerApiBaseUrl(
            "http://192.168.1.10:9696",
            new Uri("http://192.168.1.10:9696/login"));

        Assert.Equal("http://192.168.1.10:9696", resolved);
    }

    [Fact]
    public void ResolveIndexerApiBaseUrl_WhenRedirectChangesHost_UsesTypedBase()
    {
        var resolved = ProwlarrImportUrlPlanner.ResolveIndexerApiBaseUrl(
            "http://192.168.1.10:9696",
            new Uri("http://192.168.1.11:9696/api/v1/indexer"));

        Assert.Equal("http://192.168.1.10:9696", resolved);
    }

    [Fact]
    public void ResolveIndexerApiBaseUrl_WhenRedirectDowngradesScheme_UsesTypedBase()
    {
        var resolved = ProwlarrImportUrlPlanner.ResolveIndexerApiBaseUrl(
            "https://192.168.1.10:9696",
            new Uri("http://192.168.1.10:9696/prowlarr/api/v1/indexer"));

        Assert.Equal("https://192.168.1.10:9696", resolved);
    }

    [Fact]
    public void StripUserInfo_RemovesCredentials()
    {
        var stripped = ProwlarrImportUrlPlanner.StripUserInfo(
            new Uri("http://user:pass@192.168.1.10:9696/prowlarr/api/v1/indexer"));

        Assert.Equal("http://192.168.1.10:9696/prowlarr/api/v1/indexer", stripped.ToString());
        Assert.True(string.IsNullOrEmpty(stripped.UserInfo));
    }

    [Fact]
    public void CanFollowRedirect_AllowsSameHostHttpToHttpsIncludingPortChange()
    {
        Assert.True(ProwlarrImportUrlPlanner.CanFollowRedirect(
            new Uri("http://192.168.1.10:9696"),
            new Uri("https://192.168.1.10/prowlarr/api/v1/indexer"),
            out var reason));
        Assert.Empty(reason);
    }

    [Fact]
    public void CanFollowRedirect_RejectsHttpsToHttp()
    {
        Assert.False(ProwlarrImportUrlPlanner.CanFollowRedirect(
            new Uri("https://192.168.1.10:9696"),
            new Uri("http://192.168.1.10:9696/prowlarr/api/v1/indexer"),
            out var reason));
        Assert.Equal("scheme-downgrade redirect", reason);
    }

    [Fact]
    public void CanFollowRedirect_RejectsSameSchemePortChange()
    {
        Assert.False(ProwlarrImportUrlPlanner.CanFollowRedirect(
            new Uri("http://192.168.1.10:9696"),
            new Uri("http://192.168.1.10:9697/api/v1/indexer"),
            out var reason));
        Assert.Equal("port-change redirect", reason);
    }
}
