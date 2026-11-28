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
using Listenarr.Tests.Common;
using Microsoft.AspNetCore.Mvc;

namespace Listenarr.Tests.Features.Api.Features.Indexers;

[Trait("Name", "IndexersControllerRedactedSecretTests")]
[Trait("Category", "IndexersController")]
public sealed class IndexersControllerRedactedSecretTests : BaseTests
{
    private const string StoredApiKey = "stored-indexer-key";

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        private readonly HttpResponseMessage _response;

        public CaptureHandler(HttpResponseMessage response)
        {
            _response = response;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(_response);
        }
    }

    [Fact]
    public async Task TestDraft_Newznab_RedactedApiKeyWithId_UsesStoredKey()
    {
        var stored = await _indexerRepository.AddAsync(new Indexer
        {
            Name = "stored",
            Type = "Usenet",
            Implementation = "Newznab",
            Url = "https://indexer.example.test",
            ApiKey = StoredApiKey,
            Categories = "3030",
            IsEnabled = true
        });

        var handler = new CaptureHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}")
        });
        var controller = MockUtils.CreateIndexersController(_provider, handler);

        var result = await controller.TestDraft(new Indexer
        {
            Id = stored.Id,
            Name = "stored",
            Type = "Usenet",
            Implementation = "Newznab",
            Url = "https://indexer.example.test",
            ApiKey = ApiResponseRedactor.RedactedValue,
            Categories = "3030",
            IsEnabled = true
        });

        Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(handler.LastRequest);
        var uri = handler.LastRequest!.RequestUri!.ToString();
        Assert.Contains("apikey=" + StoredApiKey, uri, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(ApiResponseRedactor.RedactedValue, uri, StringComparison.OrdinalIgnoreCase);
        Assert.True(handler.LastRequest.Headers.TryGetValues("X-Api-Key", out var headerValues));
        Assert.Equal(StoredApiKey, headerValues!.Single());
    }

    [Fact]
    public async Task TestDraft_Newznab_EmptyApiKeyWithId_UsesStoredKey()
    {
        var stored = await _indexerRepository.AddAsync(new Indexer
        {
            Name = "stored",
            Type = "Usenet",
            Implementation = "Newznab",
            Url = "https://indexer.example.test",
            ApiKey = StoredApiKey,
            Categories = "3030",
            IsEnabled = true
        });

        var handler = new CaptureHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}")
        });
        var controller = MockUtils.CreateIndexersController(_provider, handler);

        var result = await controller.TestDraft(new Indexer
        {
            Id = stored.Id,
            Name = "stored",
            Type = "Usenet",
            Implementation = "Newznab",
            Url = "https://indexer.example.test",
            ApiKey = string.Empty,
            Categories = "3030",
            IsEnabled = true
        });

        Assert.IsType<OkObjectResult>(result);
        Assert.NotNull(handler.LastRequest);
        Assert.Contains("apikey=" + StoredApiKey, handler.LastRequest!.RequestUri!.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(ApiResponseRedactor.RedactedValue, handler.LastRequest.RequestUri!.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task TestDraft_Newznab_RedactedApiKeyWithoutId_DoesNotSendRedactedLiteral()
    {
        var handler = new CaptureHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}")
        });
        var controller = MockUtils.CreateIndexersController(_provider, handler);

        var result = await controller.TestDraft(new Indexer
        {
            Name = "draft",
            Type = "Usenet",
            Implementation = "Newznab",
            Url = "https://indexer.example.test",
            ApiKey = ApiResponseRedactor.RedactedValue,
            Categories = "3030",
            IsEnabled = true
        });

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Null(handler.LastRequest);
    }

    [Fact]
    public async Task Update_WhenApiKeyIsRedacted_PreservesStoredKey()
    {
        var stored = await _indexerRepository.AddAsync(new Indexer
        {
            Name = "stored",
            Type = "Usenet",
            Implementation = "Newznab",
            Url = "https://indexer.example.test",
            ApiKey = StoredApiKey,
            Categories = "3030",
            IsEnabled = true
        });

        var handler = new CaptureHandler(new HttpResponseMessage(HttpStatusCode.OK));
        var controller = MockUtils.CreateIndexersController(_provider, handler);

        var result = await controller.Update(stored.Id, new Indexer
        {
            Name = "renamed",
            Type = "Usenet",
            Implementation = "Newznab",
            Url = "https://indexer.example.test/updated",
            ApiKey = ApiResponseRedactor.RedactedValue,
            Categories = "3030",
            IsEnabled = true
        });

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal(StoredApiKey, updated!.ApiKey);
        Assert.Equal("renamed", updated.Name);
    }
}
