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
using System.Text;
using Listenarr.Api.Dtos;
using Listenarr.Tests.Common;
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

    private sealed class CaptureHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responseFactory;

        public List<string> RequestedUrls { get; } = new();

        public CaptureHandler(Func<HttpRequestMessage, HttpResponseMessage> responseFactory)
        {
            _responseFactory = responseFactory;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestedUrls.Add(request.RequestUri?.ToString() ?? string.Empty);
            return Task.FromResult(_responseFactory(request));
        }
    }

    [Fact]
    public async Task ImportFromProwlarr_WhenRedirectedToUrlBase_StoresProxyUnderDiscoveredBase()
    {
        var handler = new CaptureHandler(request =>
        {
            var path = request.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.Equals("/api/v1/indexer", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.Found)
                {
                    Headers = { Location = new Uri("/prowlarr/api/v1/indexer", UriKind.Relative) }
                };
            }

            if (path.Equals("/prowlarr/api/v1/indexer", StringComparison.OrdinalIgnoreCase))
            {
                return JsonOk(IndexerPayload);
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var controller = MockUtils.CreateIndexersController(_provider, handler);
        var result = await controller.ImportFromProwlarr(new ProwlarrImportRequestDto
        {
            Url = "http://192.168.1.10",
            Port = 9696,
            ApiKey = "prowlarr-test-key"
        });

        Assert.IsType<OkObjectResult>(result);
        var imported = (await _indexerRepository.GetAllAsync()).Single();
        Assert.Equal("http://192.168.1.10:9696/prowlarr/4/api", imported.Url);
        Assert.Contains("http://192.168.1.10:9696/prowlarr/api/v1/indexer", handler.RequestedUrls);
    }

    [Fact]
    public async Task ImportFromProwlarr_WhenNoRedirect_StoresProxyUnderTypedBase()
    {
        var handler = new CaptureHandler(_ => JsonOk(IndexerPayload));
        var controller = MockUtils.CreateIndexersController(_provider, handler);

        var result = await controller.ImportFromProwlarr(new ProwlarrImportRequestDto
        {
            Url = "http://192.168.1.10",
            Port = 9696,
            ApiKey = "prowlarr-test-key"
        });

        Assert.IsType<OkObjectResult>(result);
        var imported = (await _indexerRepository.GetAllAsync()).Single();
        Assert.Equal("http://192.168.1.10:9696/4/api", imported.Url);
        Assert.Contains("http://192.168.1.10:9696/api/v1/indexer", handler.RequestedUrls);
        Assert.DoesNotContain(handler.RequestedUrls, url => url.Contains("/prowlarr/", StringComparison.OrdinalIgnoreCase));
    }

    private static HttpResponseMessage JsonOk(string json)
        => new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
}
