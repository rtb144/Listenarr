/*
 * Listenarr - Audiobook Management System
 * Copyright (C) 2024-2026 Listenarr Contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Affero General Public License as published
 * by the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 */

using System.Net;
using Listenarr.Api.Dtos;
using Listenarr.Tests.Common;
using Listenarr.Tests.Mocks.Indexers;
using Microsoft.AspNetCore.Mvc;

namespace Listenarr.Tests.Features.Api.Features.Prowlarr;

[Trait("Name", "ProwlarrImportUrlBaseTests")]
[Trait("Category", "ProwlarrIndexerImport")]
public sealed class ProwlarrImportUrlBaseTests : BaseTests
{
    private const string IndexerPayload = """
        [
          {
            "id": 4,
            "name": "UrlBase Indexer",
            "protocol": "torrent",
            "categories": [3030],
            "enable": true
          }
        ]
        """;

    private const string TaggedIndexerPayload = """
        [
          {
            "id": 4,
            "name": "Tagged UrlBase Indexer",
            "protocol": "torrent",
            "tags": [7],
            "categories": [5000],
            "enable": true
          }
        ]
        """;

    private const string TagPayload = """
        [
          { "id": 7, "label": "audiobooks" }
        ]
        """;

    [Fact]
    public async Task ImportFromProwlarr_WhenRedirectedToUrlBase_StoresProxyUnderDiscoveredBase()
    {
        var mock = new IndexerHttpApiMock();
        mock.Redirect(@"192\.168\.1\.10:9696/api/v1/indexer$", "/prowlarr/api/v1/indexer");
        mock.RespondJson(@"192\.168\.1\.10:9696/prowlarr/api/v1/indexer$", IndexerPayload);

        var result = await MockUtils.CreateIndexersController(_provider, mock).ImportFromProwlarr(
            new ProwlarrImportRequestDto
            {
                Url = "http://192.168.1.10",
                Port = 9696,
                ApiKey = "prowlarr-test-key"
            });

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("http://192.168.1.10:9696/prowlarr/4/api", (await _indexerRepository.GetAllAsync()).Single().Url);
        Assert.Contains(
            mock.RequestHistory,
            request => request.RequestUri.ToString() == "http://192.168.1.10:9696/prowlarr/api/v1/indexer");
    }

    [Fact]
    public async Task ImportFromProwlarr_WhenRedirectHasTrailingSlash_StoresProxyUnderDiscoveredBase()
    {
        var mock = new IndexerHttpApiMock();
        mock.Redirect(@"192\.168\.1\.10:9696/api/v1/indexer$", "/prowlarr/api/v1/indexer/");
        mock.RespondJson(@"192\.168\.1\.10:9696/prowlarr/api/v1/indexer/?$", IndexerPayload);

        var result = await MockUtils.CreateIndexersController(_provider, mock).ImportFromProwlarr(
            new ProwlarrImportRequestDto
            {
                Url = "http://192.168.1.10",
                Port = 9696,
                ApiKey = "prowlarr-test-key"
            });

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("http://192.168.1.10:9696/prowlarr/4/api", (await _indexerRepository.GetAllAsync()).Single().Url);
    }

    [Fact]
    public async Task ImportFromProwlarr_WhenNoRedirect_StoresProxyUnderTypedBase()
    {
        var mock = new IndexerHttpApiMock();
        mock.RespondJson(@"192\.168\.1\.10:9696/api/v1/indexer", IndexerPayload);

        var result = await MockUtils.CreateIndexersController(_provider, mock).ImportFromProwlarr(
            new ProwlarrImportRequestDto
            {
                Url = "http://192.168.1.10",
                Port = 9696,
                ApiKey = "prowlarr-test-key"
            });

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("http://192.168.1.10:9696/4/api", (await _indexerRepository.GetAllAsync()).Single().Url);
        Assert.DoesNotContain(
            mock.RequestHistory,
            request => request.RequestUri.ToString().Contains("/prowlarr/", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ImportFromProwlarr_WhenRedirectedToUrlBaseWithTagFilter_LooksUpTagsOnDiscoveredBase()
    {
        var mock = new IndexerHttpApiMock();
        mock.Redirect(@"192\.168\.1\.10:9696/api/v1/indexer$", "/prowlarr/api/v1/indexer");
        mock.RespondJson(@"192\.168\.1\.10:9696/prowlarr/api/v1/indexer$", TaggedIndexerPayload);
        mock.RespondJson(@"192\.168\.1\.10:9696/prowlarr/api/v1/tag$", TagPayload);

        var result = await MockUtils.CreateIndexersController(_provider, mock).ImportFromProwlarr(
            new ProwlarrImportRequestDto
            {
                Url = "http://192.168.1.10",
                Port = 9696,
                ApiKey = "prowlarr-test-key",
                TagFilter = "audiobooks"
            });

        Assert.IsType<OkObjectResult>(result);
        var imported = (await _indexerRepository.GetAllAsync()).Single();
        Assert.Equal("Tagged UrlBase Indexer (Prowlarr)", imported.Name);
        Assert.Equal("http://192.168.1.10:9696/prowlarr/4/api", imported.Url);
        Assert.Contains(
            mock.RequestHistory,
            request => request.RequestUri.ToString() == "http://192.168.1.10:9696/prowlarr/api/v1/tag");
        Assert.DoesNotContain(
            mock.RequestHistory,
            request => request.RequestUri.AbsolutePath.Equals("/api/v1/tag", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ImportFromProwlarr_WhenRedirectChangesHost_DoesNotForwardApiKey()
    {
        var mock = new IndexerHttpApiMock();
        mock.Redirect(@"192\.168\.1\.10:9696/api/v1/indexer$", "http://192.168.1.11:9696/api/v1/indexer");
        mock.RespondJson(@"192\.168\.1\.11:9696/api/v1/indexer$", IndexerPayload);

        var result = await MockUtils.CreateIndexersController(_provider, mock).ImportFromProwlarr(
            new ProwlarrImportRequestDto
            {
                Url = "http://192.168.1.10",
                Port = 9696,
                ApiKey = "prowlarr-test-key"
            });

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal((int)HttpStatusCode.BadGateway, objectResult.StatusCode);
        var body = System.Text.Json.JsonSerializer.Serialize(objectResult.Value);
        Assert.Contains("cross-host redirect", body, StringComparison.Ordinal);
        Assert.DoesNotContain("http://", body, StringComparison.Ordinal);
        Assert.DoesNotContain("https://", body, StringComparison.Ordinal);
        Assert.DoesNotContain("prowlarr-test-key", body, StringComparison.Ordinal);
        Assert.Empty(await _indexerRepository.GetAllAsync());
        Assert.DoesNotContain(
            mock.RequestHistory,
            request => request.RequestUri.Host == "192.168.1.11");
    }

    [Fact]
    public async Task ImportFromProwlarr_WhenRedirectDowngradesScheme_DoesNotForwardApiKey()
    {
        var mock = new IndexerHttpApiMock();
        mock.Redirect(@"192\.168\.1\.10:9696/api/v1/indexer$", "http://192.168.1.10:9696/prowlarr/api/v1/indexer");
        mock.RespondJson(@"192\.168\.1\.10:9696/prowlarr/api/v1/indexer$", IndexerPayload);

        var result = await MockUtils.CreateIndexersController(_provider, mock).ImportFromProwlarr(
            new ProwlarrImportRequestDto
            {
                Url = "https://192.168.1.10",
                Port = 9696,
                ApiKey = "prowlarr-test-key"
            });

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal((int)HttpStatusCode.BadGateway, objectResult.StatusCode);
        var body = System.Text.Json.JsonSerializer.Serialize(objectResult.Value);
        Assert.Contains("scheme-downgrade redirect", body, StringComparison.Ordinal);
        Assert.DoesNotContain("http://", body, StringComparison.Ordinal);
        Assert.DoesNotContain("https://", body, StringComparison.Ordinal);
        Assert.DoesNotContain("prowlarr-test-key", body, StringComparison.Ordinal);
        Assert.Empty(await _indexerRepository.GetAllAsync());
        Assert.DoesNotContain(
            mock.RequestHistory,
            request => string.Equals(request.RequestUri.Scheme, "http", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ImportFromProwlarr_WhenRedirectUpgradesHttpToHttps_UsesDiscoveredBase()
    {
        var mock = new IndexerHttpApiMock();
        mock.Redirect(
            @"192\.168\.1\.10:9696/api/v1/indexer$",
            "https://192.168.1.10/prowlarr/api/v1/indexer");
        mock.RespondJson(@"192\.168\.1\.10/prowlarr/api/v1/indexer$", IndexerPayload);

        var result = await MockUtils.CreateIndexersController(_provider, mock).ImportFromProwlarr(
            new ProwlarrImportRequestDto
            {
                Url = "http://192.168.1.10",
                Port = 9696,
                ApiKey = "prowlarr-test-key"
            });

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("https://192.168.1.10/prowlarr/4/api", (await _indexerRepository.GetAllAsync()).Single().Url);
    }

    [Fact]
    public async Task ImportFromProwlarr_WhenHttpUpgradesThenDowngradesToHttp_DoesNotForwardApiKey()
    {
        var mock = new IndexerHttpApiMock();
        mock.Redirect(
            @"192\.168\.1\.10:9696/api/v1/indexer$",
            "https://192.168.1.10/prowlarr/api/v1/indexer");
        mock.Redirect(
            @"192\.168\.1\.10/prowlarr/api/v1/indexer$",
            "http://192.168.1.10:9696/downgrade/api/v1/indexer");
        mock.RespondJson(@"192\.168\.1\.10:9696/downgrade/api/v1/indexer$", IndexerPayload);

        var result = await MockUtils.CreateIndexersController(_provider, mock).ImportFromProwlarr(
            new ProwlarrImportRequestDto
            {
                Url = "http://192.168.1.10",
                Port = 9696,
                ApiKey = "prowlarr-test-key"
            });

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal((int)HttpStatusCode.BadGateway, objectResult.StatusCode);
        var body = System.Text.Json.JsonSerializer.Serialize(objectResult.Value);
        Assert.Contains("scheme-downgrade redirect", body, StringComparison.Ordinal);
        Assert.DoesNotContain("http://", body, StringComparison.Ordinal);
        Assert.DoesNotContain("https://", body, StringComparison.Ordinal);
        Assert.DoesNotContain("prowlarr-test-key", body, StringComparison.Ordinal);
        Assert.Empty(await _indexerRepository.GetAllAsync());
        var history = mock.RequestHistory;
        Assert.DoesNotContain(
            history,
            request => request.RequestUri.AbsolutePath.Contains("/downgrade/", StringComparison.OrdinalIgnoreCase));
        var httpsIndex = history
            .Select((request, index) => (request, index))
            .Where(item => string.Equals(item.request.RequestUri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
            .Select(item => item.index)
            .DefaultIfEmpty(-1)
            .First();
        Assert.DoesNotContain(
            history.Skip(httpsIndex + 1),
            request => string.Equals(request.RequestUri.Scheme, "http", StringComparison.OrdinalIgnoreCase)
                       && request.GetHeaderValues("X-Api-Key").Count > 0);
    }

    [Fact]
    public async Task ImportFromProwlarr_WhenRedirectChangesPortOnSameScheme_DoesNotForwardApiKey()
    {
        var mock = new IndexerHttpApiMock();
        mock.Redirect(@"192\.168\.1\.10:9696/api/v1/indexer$", "http://192.168.1.10:9697/api/v1/indexer");
        mock.RespondJson(@"192\.168\.1\.10:9697/api/v1/indexer$", IndexerPayload);

        var result = await MockUtils.CreateIndexersController(_provider, mock).ImportFromProwlarr(
            new ProwlarrImportRequestDto
            {
                Url = "http://192.168.1.10",
                Port = 9696,
                ApiKey = "prowlarr-test-key"
            });

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal((int)HttpStatusCode.BadGateway, objectResult.StatusCode);
        var body = System.Text.Json.JsonSerializer.Serialize(objectResult.Value);
        Assert.Contains("port-change", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("prowlarr-test-key", body, StringComparison.Ordinal);
        Assert.DoesNotContain(
            mock.RequestHistory,
            request => request.RequestUri.Port == 9697);
    }

    [Fact]
    public async Task ImportFromProwlarr_WhenRedirectIncludesUserInfo_DoesNotSendCredentials()
    {
        var mock = new IndexerHttpApiMock();
        mock.Redirect(
            @"192\.168\.1\.10:9696/api/v1/indexer$",
            "http://user:pass@192.168.1.10:9696/prowlarr/api/v1/indexer");
        mock.RespondJson(@"192\.168\.1\.10:9696/prowlarr/api/v1/indexer$", IndexerPayload);

        var result = await MockUtils.CreateIndexersController(_provider, mock).ImportFromProwlarr(
            new ProwlarrImportRequestDto
            {
                Url = "http://192.168.1.10",
                Port = 9696,
                ApiKey = "prowlarr-test-key"
            });

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal((int)HttpStatusCode.BadGateway, objectResult.StatusCode);
        var body = System.Text.Json.JsonSerializer.Serialize(objectResult.Value);
        Assert.DoesNotContain("user", body, StringComparison.Ordinal);
        Assert.DoesNotContain("pass", body, StringComparison.Ordinal);
        Assert.DoesNotContain("prowlarr-test-key", body, StringComparison.Ordinal);
        Assert.All(mock.RequestHistory, request => Assert.True(string.IsNullOrEmpty(request.RequestUri.UserInfo)));
        Assert.DoesNotContain(
            mock.RequestHistory,
            request => request.RequestUri.AbsolutePath.Contains("/prowlarr/", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ImportFromProwlarr_WhenTagLookupRedirectIsRefused_SurfacesRedirectReason()
    {
        var mock = new IndexerHttpApiMock();
        mock.RespondJson(@"192\.168\.1\.10:9696/api/v1/indexer$", TaggedIndexerPayload);
        mock.Redirect(@"192\.168\.1\.10:9696/api/v1/tag", "http://192.168.1.11:9696/api/v1/tag");
        mock.RespondJson(@"192\.168\.1\.11:9696/api/v1/tag$", TagPayload);

        var result = await MockUtils.CreateIndexersController(_provider, mock).ImportFromProwlarr(
            new ProwlarrImportRequestDto
            {
                Url = "http://192.168.1.10",
                Port = 9696,
                ApiKey = "prowlarr-test-key",
                TagFilter = "audiobooks"
            });

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal((int)HttpStatusCode.BadGateway, objectResult.StatusCode);
        var body = System.Text.Json.JsonSerializer.Serialize(objectResult.Value);
        Assert.Contains("tag lookup redirect was refused", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("cross-host redirect", body, StringComparison.Ordinal);
        Assert.DoesNotContain("tags required for tag-filtered import", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("http://", body, StringComparison.Ordinal);
        Assert.DoesNotContain("prowlarr-test-key", body, StringComparison.Ordinal);
        Assert.Empty(await _indexerRepository.GetAllAsync());
        Assert.DoesNotContain(
            mock.RequestHistory,
            request => request.RequestUri.Host == "192.168.1.11");
    }
}
