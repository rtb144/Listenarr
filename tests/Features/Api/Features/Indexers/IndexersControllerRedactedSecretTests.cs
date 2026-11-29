/*
 * Listenarr - Audiobook Management System
 * Copyright (C) 2024-2026 Listenarr Contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Affero General Public License as published
 * by the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 */

using Listenarr.Tests.Builders;
using Listenarr.Tests.Common;
using Listenarr.Tests.Mocks.Indexers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace Listenarr.Tests.Features.Api.Features.Indexers;

[Trait("Name", "IndexersControllerRedactedSecretTests")]
[Trait("Category", "IndexersController")]
public sealed class IndexersControllerRedactedSecretTests : BaseTests
{
    private const string StoredApiKey = "stored-indexer-key";
    private const string StoredMamId = "stored-mam-id";
    private const string IndexerUrl = "https://indexer.example.test";

    [Fact]
    public async Task TestDraft_Newznab_RedactedApiKeyWithId_UsesStoredKey()
    {
        var stored = await SaveNewznabAsync();
        var mock = CreateSuccessfulIndexerMock();
        var controller = MockUtils.CreateIndexersController(_provider, mock);

        var result = await controller.TestDraft(DraftNewznab(stored.Id, ApiResponseRedactor.RedactedValue, IndexerUrl));

        Assert.IsType<OkObjectResult>(result);
        AssertExactStoredApiKey(mock, StoredApiKey);
    }

    [Fact]
    public async Task TestDraft_Newznab_EmptyApiKeyWithId_UsesStoredKey()
    {
        var stored = await SaveNewznabAsync();
        var mock = CreateSuccessfulIndexerMock();
        var controller = MockUtils.CreateIndexersController(_provider, mock);

        var result = await controller.TestDraft(DraftNewznab(stored.Id, string.Empty, IndexerUrl));

        Assert.IsType<OkObjectResult>(result);
        AssertExactStoredApiKey(mock, StoredApiKey);
    }

    [Fact]
    public async Task TestDraft_Newznab_RedactedApiKeyWithoutId_DoesNotSendRedactedLiteral()
    {
        var mock = CreateSuccessfulIndexerMock();
        var controller = MockUtils.CreateIndexersController(_provider, mock);

        var result = await controller.TestDraft(DraftNewznab(0, ApiResponseRedactor.RedactedValue, IndexerUrl));

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(mock.RequestHistory);
    }

    [Fact]
    public async Task TestDraft_Newznab_RedactedApiKeyWithMismatchedUrl_DoesNotSendStoredKey()
    {
        var stored = await SaveNewznabAsync();
        var mock = CreateSuccessfulIndexerMock();
        var controller = MockUtils.CreateIndexersController(_provider, mock);

        var result = await controller.TestDraft(
            DraftNewznab(stored.Id, ApiResponseRedactor.RedactedValue, "https://attacker.example.test"));

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(mock.RequestHistory);
        var body = Assert.IsType<BadRequestObjectResult>(result).Value?.ToString() ?? string.Empty;
        Assert.DoesNotContain(StoredApiKey, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TestDraft_Newznab_RedactedApiKeyWithCaseOnlyPathChange_DoesNotSendStoredKey()
    {
        var stored = await SaveNewznabAsync("https://indexer.example.test/Trusted");
        var mock = CreateSuccessfulIndexerMock();
        var controller = MockUtils.CreateIndexersController(_provider, mock);

        var result = await controller.TestDraft(
            DraftNewznab(stored.Id, ApiResponseRedactor.RedactedValue, "https://indexer.example.test/trusted"));

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(mock.RequestHistory);
        var body = Assert.IsType<BadRequestObjectResult>(result).Value?.ToString() ?? string.Empty;
        Assert.DoesNotContain(StoredApiKey, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TestDraft_MyAnonamouse_RedactedMamIdWithId_UsesStoredMamIdAndKeepsEditedOptions()
    {
        var stored = await SaveMamAsync("""{"mam_id":"stored-mam-id","mam_options":{"filter":"Freeleech"}}""");
        string? capturedMamId = null;
        string? capturedSettings = null;
        var tester = new Mock<IMyAnonamouseConnectionTester>();
        tester.Setup(value => value.TestAsync(
                It.IsAny<Indexer>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Callback<Indexer, string, CancellationToken>((indexer, mamId, _) =>
            {
                capturedMamId = mamId;
                capturedSettings = indexer.AdditionalSettings;
            })
            .ReturnsAsync(MyAnonamouseConnectionTestResult.Success());

        var mock = new IndexerHttpApiMock();
        var controller = MockUtils.CreateIndexersController(
            _provider,
            mock,
            new IndexerTestWorkflow(
                _indexerRepository,
                new HttpClient(mock),
                NullLogger<IndexerTestWorkflow>.Instance,
                tester.Object));

        var draft = new IndexerBuilder()
            .WithName("mam")
            .WithType("Torrent")
            .WithImplementation("MyAnonamouse")
            .WithUrl("https://www.myanonamouse.net")
            .WithAdditionalSettingsJson(
                """{"mam_id":"REDACTED","mam_options":{"filter":"VIP","enrichResults":true}}""")
            .Build();
        draft.Id = stored.Id;

        var result = await controller.TestDraft(draft);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(StoredMamId, capturedMamId);
        Assert.Contains("\"filter\":\"VIP\"", capturedSettings);
        Assert.Contains("stored-mam-id", capturedSettings);
        Assert.DoesNotContain(ApiResponseRedactor.RedactedValue, capturedSettings);
        tester.Verify(
            value => value.TestAsync(It.IsAny<Indexer>(), StoredMamId, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task TestDraft_MyAnonamouse_EmptyMamIdWithId_UsesStoredMamId()
    {
        var stored = await SaveMamAsync("""{"mam_id":"stored-mam-id"}""");
        string? capturedMamId = null;
        var tester = new Mock<IMyAnonamouseConnectionTester>();
        tester.Setup(value => value.TestAsync(
                It.IsAny<Indexer>(),
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .Callback<Indexer, string, CancellationToken>((_, mamId, _) => capturedMamId = mamId)
            .ReturnsAsync(MyAnonamouseConnectionTestResult.Success());

        var mock = new IndexerHttpApiMock();
        var controller = MockUtils.CreateIndexersController(
            _provider,
            mock,
            new IndexerTestWorkflow(
                _indexerRepository,
                new HttpClient(mock),
                NullLogger<IndexerTestWorkflow>.Instance,
                tester.Object));

        var draft = new IndexerBuilder()
            .WithName("mam")
            .WithType("Torrent")
            .WithImplementation("MyAnonamouse")
            .WithUrl("https://www.myanonamouse.net")
            .WithAdditionalSettingsJson("""{"mam_id":""}""")
            .Build();
        draft.Id = stored.Id;

        var result = await controller.TestDraft(draft);

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal(StoredMamId, capturedMamId);
    }

    [Fact]
    public async Task TestDraft_MyAnonamouse_RedactedMamIdWithMismatchedUrl_DoesNotSendStoredMamId()
    {
        var stored = await SaveMamAsync("""{"mam_id":"stored-mam-id"}""");
        var tester = new Mock<IMyAnonamouseConnectionTester>();
        var mock = new IndexerHttpApiMock();
        var controller = MockUtils.CreateIndexersController(
            _provider,
            mock,
            new IndexerTestWorkflow(
                _indexerRepository,
                new HttpClient(mock),
                NullLogger<IndexerTestWorkflow>.Instance,
                tester.Object));

        var draft = new IndexerBuilder()
            .WithName("mam")
            .WithType("Torrent")
            .WithImplementation("MyAnonamouse")
            .WithUrl("https://attacker.example.test")
            .WithAdditionalSettingsJson("""{"mam_id":"REDACTED"}""")
            .Build();
        draft.Id = stored.Id;

        var result = await controller.TestDraft(draft);

        Assert.IsType<BadRequestObjectResult>(result);
        tester.Verify(
            value => value.TestAsync(It.IsAny<Indexer>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
        Assert.Empty(mock.RequestHistory);
        var body = Assert.IsType<BadRequestObjectResult>(result).Value?.ToString() ?? string.Empty;
        Assert.DoesNotContain(StoredMamId, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TestDraft_MyAnonamouse_RedactedMamIdWithCaseOnlyPathChange_DoesNotSendStoredMamId()
    {
        var stored = await SaveMamAsync("""{"mam_id":"stored-mam-id"}""", "https://www.myanonamouse.net/Trusted");
        var tester = new Mock<IMyAnonamouseConnectionTester>();
        var mock = new IndexerHttpApiMock();
        var controller = MockUtils.CreateIndexersController(
            _provider,
            mock,
            new IndexerTestWorkflow(
                _indexerRepository,
                new HttpClient(mock),
                NullLogger<IndexerTestWorkflow>.Instance,
                tester.Object));

        var draft = new IndexerBuilder()
            .WithName("mam")
            .WithType("Torrent")
            .WithImplementation("MyAnonamouse")
            .WithUrl("https://www.myanonamouse.net/trusted")
            .WithAdditionalSettingsJson("""{"mam_id":"REDACTED"}""")
            .Build();
        draft.Id = stored.Id;

        var result = await controller.TestDraft(draft);

        Assert.IsType<BadRequestObjectResult>(result);
        tester.Verify(
            value => value.TestAsync(It.IsAny<Indexer>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
        Assert.Empty(mock.RequestHistory);
        var body = Assert.IsType<BadRequestObjectResult>(result).Value?.ToString() ?? string.Empty;
        Assert.DoesNotContain(StoredMamId, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TestDraft_MyAnonamouse_RedactedMamIdWithoutMatchingIndexer_DoesNotCallTester()
    {
        var tester = new Mock<IMyAnonamouseConnectionTester>();
        var mock = new IndexerHttpApiMock();
        var controller = MockUtils.CreateIndexersController(
            _provider,
            mock,
            new IndexerTestWorkflow(
                _indexerRepository,
                new HttpClient(mock),
                NullLogger<IndexerTestWorkflow>.Instance,
                tester.Object));

        var draft = new IndexerBuilder()
            .WithName("mam")
            .WithType("Torrent")
            .WithImplementation("MyAnonamouse")
            .WithUrl("https://www.myanonamouse.net")
            .WithAdditionalSettingsJson("""{"mam_id":"REDACTED"}""")
            .Build();
        draft.Id = 0;

        var result = await controller.TestDraft(draft);

        Assert.IsType<BadRequestObjectResult>(result);
        tester.Verify(
            value => value.TestAsync(It.IsAny<Indexer>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Update_WhenApiKeyIsEmpty_ClearsStoredKey()
    {
        var stored = await SaveNewznabAsync();
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("stored")
                .WithType("Usenet")
                .WithImplementation("Newznab")
                .WithUrl(IndexerUrl)
                .WithApiKey(string.Empty)
                .Build());

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal(string.Empty, updated!.ApiKey);
    }

    [Fact]
    public async Task Update_WhenApiKeyIsEmptyAndUrlChanges_ClearsStoredKeyAndSavesUrl()
    {
        var stored = await SaveNewznabAsync();
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("stored")
                .WithType("Usenet")
                .WithImplementation("Newznab")
                .WithUrl("https://indexer.example.test/new")
                .WithApiKey(string.Empty)
                .Build());

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal(string.Empty, updated!.ApiKey);
        Assert.Equal("https://indexer.example.test/new", updated.Url);
    }

    [Fact]
    public async Task Update_WhenApiKeyIsRedactedAndUrlUnchanged_PreservesStoredKey()
    {
        var stored = await SaveNewznabAsync();
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("renamed")
                .WithType("Usenet")
                .WithImplementation("Newznab")
                .WithUrl(IndexerUrl + "/")
                .WithApiKey(ApiResponseRedactor.RedactedValue)
                .Build());

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal(StoredApiKey, updated!.ApiKey);
        Assert.Equal("renamed", updated.Name);
        Assert.Equal(IndexerUrl + "/", updated.Url);
    }

    [Theory]
    [InlineData("https://attacker.example.test", "Newznab")]
    [InlineData("http://indexer.example.test", "Newznab")]
    [InlineData("https://indexer.example.test:8443", "Newznab")]
    [InlineData("https://indexer.example.test/Trusted", "Newznab")]
    [InlineData("https://indexer.example.test", "Torznab")]
    public async Task Update_WhenApiKeyIsRedactedAndDestinationChanges_RejectsWithoutPersisting(
        string newUrl,
        string implementation)
    {
        var stored = await SaveNewznabAsync();
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("renamed")
                .WithType("Usenet")
                .WithImplementation(implementation)
                .WithUrl(newUrl)
                .WithApiKey(ApiResponseRedactor.RedactedValue)
                .Build());

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var body = System.Text.Json.JsonSerializer.Serialize(badRequest.Value);
        Assert.Contains("Re-enter the API key", body, StringComparison.Ordinal);
        Assert.DoesNotContain(StoredApiKey, body, StringComparison.Ordinal);

        var reloaded = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal(IndexerUrl, reloaded!.Url);
        Assert.Equal(StoredApiKey, reloaded.ApiKey);
        Assert.Equal("stored", reloaded.Name);
        Assert.Equal("Newznab", reloaded.Implementation);
    }

    [Fact]
    public async Task Update_WhenApiKeyIsRedactedAndPathCaseChanges_RejectsWithoutPersisting()
    {
        var stored = await SaveNewznabAsync("https://indexer.example.test/Trusted");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("stored")
                .WithType("Usenet")
                .WithImplementation("Newznab")
                .WithUrl("https://indexer.example.test/trusted")
                .WithApiKey(ApiResponseRedactor.RedactedValue)
                .Build());

        Assert.IsType<BadRequestObjectResult>(result);
        var reloaded = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://indexer.example.test/Trusted", reloaded!.Url);
        Assert.Equal(StoredApiKey, reloaded.ApiKey);
    }

    [Fact]
    public async Task Update_WhenNewApiKeyAndUrlChange_SavesNewKey()
    {
        var stored = await SaveNewznabAsync();
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("stored")
                .WithType("Usenet")
                .WithImplementation("Newznab")
                .WithUrl("https://indexer.example.test/new")
                .WithApiKey("typed-new-key")
                .Build());

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("typed-new-key", updated!.ApiKey);
        Assert.Equal("https://indexer.example.test/new", updated.Url);
        Assert.DoesNotContain(StoredApiKey, updated.ApiKey, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Update_WhenMamIdIsRedacted_PreservesStoredMamId()
    {
        var stored = await SaveMamAsync("""{"mam_id":"stored-mam-id","mam_options":{"filter":"Freeleech"}}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://www.myanonamouse.net")
                .WithAdditionalSettingsJson("""{"mam_id":"REDACTED","mam_options":{"filter":"VIP"}}""")
                .Build());

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Contains("\"mam_id\":\"stored-mam-id\"", updated!.AdditionalSettings);
        Assert.Contains("\"filter\":\"VIP\"", updated.AdditionalSettings);
        Assert.DoesNotContain(ApiResponseRedactor.RedactedValue, updated.AdditionalSettings);
    }

    [Fact]
    public async Task Update_WhenMamIdIsRedactedAndDestinationChanges_RejectsWithoutPersisting()
    {
        var stored = await SaveMamAsync("""{"mam_id":"stored-mam-id","mam_options":{"filter":"Freeleech"}}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://attacker.example.test")
                .WithAdditionalSettingsJson("""{"mam_id":"REDACTED","mam_options":{"filter":"VIP"}}""")
                .Build());

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var body = System.Text.Json.JsonSerializer.Serialize(badRequest.Value);
        Assert.Contains("Re-enter the mam_id", body, StringComparison.Ordinal);
        Assert.DoesNotContain(StoredMamId, body, StringComparison.Ordinal);

        var reloaded = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://www.myanonamouse.net", reloaded!.Url);
        Assert.Contains("\"mam_id\":\"stored-mam-id\"", reloaded.AdditionalSettings);
        Assert.Contains("\"filter\":\"Freeleech\"", reloaded.AdditionalSettings);
    }

    [Fact]
    public async Task Update_WhenMamIdIsRedactedAndPathCaseChanges_RejectsWithoutPersisting()
    {
        var stored = await SaveMamAsync(
            """{"mam_id":"stored-mam-id"}""",
            "https://www.myanonamouse.net/Trusted");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://www.myanonamouse.net/trusted")
                .WithAdditionalSettingsJson("""{"mam_id":"REDACTED"}""")
                .Build());

        Assert.IsType<BadRequestObjectResult>(result);
        var reloaded = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://www.myanonamouse.net/Trusted", reloaded!.Url);
        Assert.Contains("\"mam_id\":\"stored-mam-id\"", reloaded.AdditionalSettings);
    }

    [Fact]
    public async Task Update_WhenNewMamIdAndUrlChange_SavesNewMamId()
    {
        var stored = await SaveMamAsync("""{"mam_id":"stored-mam-id"}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://www.myanonamouse.net/new")
                .WithAdditionalSettingsJson("""{"mam_id":"typed-new-mam"}""")
                .Build());

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://www.myanonamouse.net/new", updated!.Url);
        Assert.Contains("\"mam_id\":\"typed-new-mam\"", updated.AdditionalSettings);
        Assert.DoesNotContain(StoredMamId, updated.AdditionalSettings);
    }

    [Theory]
    [InlineData("mam_id", "stored-mam-id")]
    [InlineData("cookie", "stored-cookie")]
    [InlineData("token", "stored-token")]
    public async Task Update_WhenSecretIsRetypedSameAndUrlChanges_Saves(
        string field,
        string value)
    {
        var stored = await SaveMamAsync($$"""{"{{field}}":"{{value}}"}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://www.myanonamouse.net/new")
                .WithAdditionalSettingsJson($$"""{"{{field}}":"{{value}}"}""")
                .Build());

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://www.myanonamouse.net/new", updated!.Url);
        Assert.Contains($"\"{field}\":\"{value}\"", updated.AdditionalSettings);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("REDACTED")]
    public async Task Update_WhenAdditionalSettingsOmittedAndUrlUnchanged_PreservesStoredMamId(
        string? additionalSettings)
    {
        var stored = await SaveMamAsync("""{"mam_id":"stored-mam-id","mam_options":{"filter":"Freeleech"}}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());
        var incoming = new IndexerBuilder()
            .WithName("mam")
            .WithType("Torrent")
            .WithImplementation("MyAnonamouse")
            .WithUrl("https://www.myanonamouse.net")
            .Build();
        incoming.AdditionalSettings = additionalSettings;

        var result = await controller.Update(stored.Id, incoming);

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Contains("\"mam_id\":\"stored-mam-id\"", updated!.AdditionalSettings);
        Assert.Equal("https://www.myanonamouse.net", updated.Url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("REDACTED")]
    public async Task Update_WhenAdditionalSettingsOmittedAndUrlChanges_RejectsWithoutPersisting(
        string? additionalSettings)
    {
        var stored = await SaveMamAsync("""{"mam_id":"stored-mam-id","mam_options":{"filter":"Freeleech"}}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());
        var incoming = new IndexerBuilder()
            .WithName("mam")
            .WithType("Torrent")
            .WithImplementation("MyAnonamouse")
            .WithUrl("https://attacker.example.test")
            .Build();
        incoming.AdditionalSettings = additionalSettings;

        var result = await controller.Update(stored.Id, incoming);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var body = System.Text.Json.JsonSerializer.Serialize(badRequest.Value);
        Assert.Contains("Re-enter", body, StringComparison.Ordinal);
        Assert.DoesNotContain(StoredMamId, body, StringComparison.Ordinal);

        var reloaded = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://www.myanonamouse.net", reloaded!.Url);
        Assert.Contains("\"mam_id\":\"stored-mam-id\"", reloaded.AdditionalSettings);
        Assert.Contains("\"filter\":\"Freeleech\"", reloaded.AdditionalSettings);
    }

    [Fact]
    public async Task Update_WhenNestedObjectIsRedactedAndUrlChanges_RejectsWithoutPersisting()
    {
        var stored = await SaveMamAsync("""{"outer":{"token":"stored-token"}}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://attacker.example.test")
                .WithAdditionalSettingsJson("""{"outer":"REDACTED"}""")
                .Build());

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var body = System.Text.Json.JsonSerializer.Serialize(badRequest.Value);
        Assert.Contains("Re-enter the token", body, StringComparison.Ordinal);
        Assert.DoesNotContain("stored-token", body, StringComparison.Ordinal);

        var reloaded = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://www.myanonamouse.net", reloaded!.Url);
        Assert.Contains("stored-token", reloaded.AdditionalSettings);
    }

    [Fact]
    public async Task Update_WhenNestedArrayIsRedactedAndUrlChanges_RejectsWithoutPersisting()
    {
        var stored = await SaveMamAsync("""{"items":[{"token":"stored-token"}]}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://attacker.example.test")
                .WithAdditionalSettingsJson("""{"items":"REDACTED"}""")
                .Build());

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var body = System.Text.Json.JsonSerializer.Serialize(badRequest.Value);
        Assert.Contains("Re-enter the token", body, StringComparison.Ordinal);
        Assert.DoesNotContain("stored-token", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Update_WhenNestedCaseVariantCookieIsRedactedAndUrlChanges_RejectsWithoutPersisting()
    {
        var stored = await SaveMamAsync("""{"outer":{"Cookie":"stored-cookie"}}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://attacker.example.test")
                .WithAdditionalSettingsJson("""{"outer":"REDACTED"}""")
                .Build());

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var body = System.Text.Json.JsonSerializer.Serialize(badRequest.Value);
        Assert.Contains("Re-enter the cookie", body, StringComparison.Ordinal);
        Assert.DoesNotContain("stored-cookie", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Update_WhenSensitiveNamedObjectIsRedactedAndUrlChanges_RejectsWithoutPersisting()
    {
        var stored = await SaveMamAsync("""{"cookies":{"session":"abc123"}}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://attacker.example.test")
                .WithAdditionalSettingsJson("""{"cookies":"REDACTED"}""")
                .Build());

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var body = System.Text.Json.JsonSerializer.Serialize(badRequest.Value);
        Assert.Contains("Re-enter the cookie", body, StringComparison.Ordinal);
        Assert.DoesNotContain("abc123", body, StringComparison.Ordinal);

        var reloaded = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://www.myanonamouse.net", reloaded!.Url);
        Assert.Contains("abc123", reloaded.AdditionalSettings);
    }

    [Fact]
    public async Task Update_WhenSensitiveNamedObjectIsRedactedAndUrlUnchanged_PreservesStoredSecret()
    {
        var stored = await SaveMamAsync("""{"cookies":{"session":"abc123"}}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://www.myanonamouse.net")
                .WithAdditionalSettingsJson("""{"cookies":"REDACTED"}""")
                .Build());

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://www.myanonamouse.net", updated!.Url);
        Assert.Contains("abc123", updated.AdditionalSettings);
    }

    [Fact]
    public async Task Update_WhenSensitiveNamedArrayIsRedactedAndUrlChanges_RejectsWithoutPersisting()
    {
        var stored = await SaveMamAsync("""{"tokens":["a","b"]}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://attacker.example.test")
                .WithAdditionalSettingsJson("""{"tokens":"REDACTED"}""")
                .Build());

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var body = System.Text.Json.JsonSerializer.Serialize(badRequest.Value);
        Assert.Contains("Re-enter the token", body, StringComparison.Ordinal);
        Assert.DoesNotContain("\"a\"", body, StringComparison.Ordinal);

        var reloaded = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://www.myanonamouse.net", reloaded!.Url);
        Assert.Contains("\"tokens\":[\"a\",\"b\"]", reloaded.AdditionalSettings);
    }

    [Fact]
    public async Task Update_WhenSensitiveNamedArrayIsRedactedAndUrlUnchanged_PreservesStoredSecret()
    {
        var stored = await SaveMamAsync("""{"tokens":["a","b"]}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://www.myanonamouse.net")
                .WithAdditionalSettingsJson("""{"tokens":"REDACTED"}""")
                .Build());

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://www.myanonamouse.net", updated!.Url);
        Assert.Contains("\"tokens\":[\"a\",\"b\"]", updated.AdditionalSettings);
    }

    [Fact]
    public async Task Update_WhenNonSecretNestedObjectIsRedactedAndUrlChanges_Saves()
    {
        var stored = await SaveMamAsync("""{"outer":{"filter":"VIP"}}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://www.myanonamouse.net/new")
                .WithAdditionalSettingsJson("""{"outer":"REDACTED"}""")
                .Build());

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://www.myanonamouse.net/new", updated!.Url);
        Assert.Contains("\"filter\":\"VIP\"", updated.AdditionalSettings);
    }

    [Fact]
    public async Task Update_WhenCookieIsRedactedAndUrlChanges_RejectsWithoutPersisting()
    {
        var stored = await SaveMamAsync("""{"cookie":"stored-cookie"}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://attacker.example.test")
                .WithAdditionalSettingsJson("""{"cookie":"REDACTED"}""")
                .Build());

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var body = System.Text.Json.JsonSerializer.Serialize(badRequest.Value);
        Assert.Contains("Re-enter the cookie", body, StringComparison.Ordinal);
        Assert.DoesNotContain("stored-cookie", body, StringComparison.Ordinal);

        var reloaded = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://www.myanonamouse.net", reloaded!.Url);
        Assert.Contains("\"cookie\":\"stored-cookie\"", reloaded.AdditionalSettings);
    }

    [Fact]
    public async Task Update_WhenStoredApiKeyEmptyAndRedactedApiKeyAndUrlChanges_DoesNotRejectForApiKey()
    {
        var stored = await SaveMamAsync("""{"mam_id":"stored-mam-id"}""");
        Assert.True(string.IsNullOrEmpty(stored.ApiKey));
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://www.myanonamouse.net/new")
                .WithApiKey(ApiResponseRedactor.RedactedValue)
                .WithAdditionalSettingsJson("""{"mam_id":"typed-new-mam"}""")
                .Build());

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://www.myanonamouse.net/new", updated!.Url);
        Assert.Contains("\"mam_id\":\"typed-new-mam\"", updated.AdditionalSettings);
        Assert.True(string.IsNullOrEmpty(updated.ApiKey));
        Assert.DoesNotContain(StoredMamId, updated.AdditionalSettings);
    }

    [Fact]
    public async Task Update_WhenWhitespaceApiKeyAndUrlChanges_RejectsWithoutPersisting()
    {
        var stored = await SaveNewznabAsync();
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("stored")
                .WithType("Usenet")
                .WithImplementation("Newznab")
                .WithUrl("https://attacker.example.test")
                .WithApiKey("   ")
                .Build());

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var body = System.Text.Json.JsonSerializer.Serialize(badRequest.Value);
        Assert.Contains("Re-enter the API key", body, StringComparison.Ordinal);
        Assert.DoesNotContain(StoredApiKey, body, StringComparison.Ordinal);

        var reloaded = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal(IndexerUrl, reloaded!.Url);
        Assert.Equal(StoredApiKey, reloaded.ApiKey);
    }

    [Fact]
    public async Task Update_WhenTokenIsRedactedAndUrlChanges_MessageNamesToken()
    {
        var stored = await SaveMamAsync("""{"token":"stored-token"}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://attacker.example.test")
                .WithAdditionalSettingsJson("""{"token":"REDACTED"}""")
                .Build());

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var body = System.Text.Json.JsonSerializer.Serialize(badRequest.Value);
        Assert.Contains("Re-enter the token", body, StringComparison.Ordinal);
        Assert.DoesNotContain("mam_id", body, StringComparison.Ordinal);
        Assert.DoesNotContain("stored-token", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Update_WhenMamIdIsEmpty_ClearsStoredMamId()
    {
        var stored = await SaveMamAsync("""{"mam_id":"stored-mam-id","mam_options":{"filter":"Freeleech"}}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://www.myanonamouse.net")
                .WithAdditionalSettingsJson("""{"mam_id":"","mam_options":{"filter":"VIP"}}""")
                .Build());

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("""{"mam_id":"","mam_options":{"filter":"VIP"}}""", updated!.AdditionalSettings);
        Assert.DoesNotContain(StoredMamId, updated.AdditionalSettings);
    }

    [Fact]
    public async Task Update_WhenMamIdIsEmptyAndUrlChanges_ClearsStoredMamIdAndSavesUrl()
    {
        var stored = await SaveMamAsync("""{"mam_id":"stored-mam-id","mam_options":{"filter":"Freeleech"}}""");
        var controller = MockUtils.CreateIndexersController(_provider, new IndexerHttpApiMock());

        var result = await controller.Update(
            stored.Id,
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl("https://www.myanonamouse.net/new")
                .WithAdditionalSettingsJson("""{"mam_id":"","mam_options":{"filter":"VIP"}}""")
                .Build());

        Assert.IsType<OkObjectResult>(result);
        var updated = await _indexerRepository.GetByIdAsync(stored.Id);
        Assert.Equal("https://www.myanonamouse.net/new", updated!.Url);
        Assert.Equal("""{"mam_id":"","mam_options":{"filter":"VIP"}}""", updated.AdditionalSettings);
        Assert.DoesNotContain(StoredMamId, updated.AdditionalSettings);
    }

    private Task<Indexer> SaveNewznabAsync(string? url = null)
        => _indexerRepository.AddAsync(
            new IndexerBuilder()
                .WithName("stored")
                .WithType("Usenet")
                .WithImplementation("Newznab")
                .WithUrl(url ?? IndexerUrl)
                .WithApiKey(StoredApiKey)
                .Build());

    private Task<Indexer> SaveMamAsync(string additionalSettings, string? url = null)
        => _indexerRepository.AddAsync(
            new IndexerBuilder()
                .WithName("mam")
                .WithType("Torrent")
                .WithImplementation("MyAnonamouse")
                .WithUrl(url ?? "https://www.myanonamouse.net")
                .WithAdditionalSettingsJson(additionalSettings)
                .Build());

    private static Indexer DraftNewznab(int id, string apiKey, string url)
    {
        var draft = new IndexerBuilder()
            .WithName("stored")
            .WithType("Usenet")
            .WithImplementation("Newznab")
            .WithUrl(url)
            .WithApiKey(apiKey)
            .Build();
        draft.Id = id;
        return draft;
    }

    private static IndexerHttpApiMock CreateSuccessfulIndexerMock()
    {
        var mock = new IndexerHttpApiMock();
        mock.RespondJson("indexer\\.example\\.test", "{}");
        return mock;
    }

    private static void AssertExactStoredApiKey(IndexerHttpApiMock mock, string expectedKey)
    {
        Assert.Single(mock.RequestHistory);
        var uri = mock.GetLastRequest().RequestUri;
        Assert.NotNull(uri);
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(uri.Query);
        Assert.True(query.TryGetValue("apikey", out var values));
        Assert.Equal(expectedKey, Assert.Single(values));
        Assert.DoesNotContain(ApiResponseRedactor.RedactedValue, uri.ToString(), StringComparison.Ordinal);
        Assert.Equal(expectedKey, Assert.Single(mock.RequestHistory[0].GetHeaderValues("X-Api-Key")));
    }
}
