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
using Listenarr.Application.Security.Outbound;
using Listenarr.Tests.Common;
using Microsoft.Extensions.Logging.Abstractions;

namespace Listenarr.Tests.Features.Application.Security.Outbound;

[Trait("Name", "OutboundRequestSecurityRedirectTests")]
[Trait("Category", "OutboundRequestSecurity")]
public sealed class OutboundRequestSecurityRedirectTests : BaseTests
{
    [Fact]
    public async Task SendWithValidatedRedirectsAsync_UsesHopOriginThenPreviousRequestUri()
    {
        var origin = new Uri("http://192.168.1.10:9696/");
        var first = new Uri("http://192.168.1.10:9696/start");
        var second = new Uri("http://192.168.1.10:9696/next");
        var hops = new List<(Uri Previous, Uri Current)>();
        var factoryUris = new List<Uri>();

        using var handler = new ScriptedHandler(
            new TrackingResponse(HttpStatusCode.Redirect)
            {
                Headers = { Location = second }
            },
            new TrackingResponse(HttpStatusCode.OK)
            {
                Content = new StringContent("ok")
            });
        using var client = new HttpClient(handler);

        var (response, _) = await OutboundRequestSecurity.SendWithValidatedRedirectsAsync(
            uri =>
            {
                factoryUris.Add(uri);
                return new HttpRequestMessage(HttpMethod.Get, uri);
            },
            first,
            client,
            NullLogger.Instance,
            allowPrivateTargets: true,
            validateHop: (previous, current) => hops.Add((previous, current)),
            hopOrigin: origin);

        using (response)
        {
            Assert.Equal(2, hops.Count);
            Assert.Equal(origin, hops[0].Previous);
            Assert.Equal(first, hops[0].Current);
            Assert.Equal(first, hops[1].Previous);
            Assert.Equal(second, hops[1].Current);
            Assert.Equal([first, second], factoryUris);
        }
    }

    [Fact]
    public async Task SendWithValidatedRedirectsAsync_WhenHopOriginIsNull_UsesInitialUriAsFirstPreviousHop()
    {
        var first = new Uri("http://192.168.1.10:9696/start");
        Uri? previous = null;
        Uri? current = null;

        using var handler = new ScriptedHandler(new TrackingResponse(HttpStatusCode.OK)
        {
            Content = new StringContent("ok")
        });
        using var client = new HttpClient(handler);

        var (response, _) = await OutboundRequestSecurity.SendWithValidatedRedirectsAsync(
            uri => new HttpRequestMessage(HttpMethod.Get, uri),
            first,
            client,
            NullLogger.Instance,
            allowPrivateTargets: true,
            validateHop: (p, c) =>
            {
                previous = p;
                current = c;
            });

        using (response)
        {
            Assert.Equal(first, previous);
            Assert.Equal(first, current);
        }
    }

    [Fact]
    public async Task SendWithValidatedRedirectsAsync_WhenValidateHopThrows_DisposesPreviousResponseAndSkipsRequestFactory()
    {
        var first = new Uri("http://192.168.1.10:9696/start");
        var redirected = new Uri("http://192.168.1.11:9696/next");
        var redirectResponse = new TrackingResponse(HttpStatusCode.Redirect)
        {
            Headers = { Location = redirected }
        };
        var factoryUris = new List<Uri>();

        using var handler = new ScriptedHandler(redirectResponse);
        using var client = new HttpClient(handler);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            OutboundRequestSecurity.SendWithValidatedRedirectsAsync(
                uri =>
                {
                    factoryUris.Add(uri);
                    return new HttpRequestMessage(HttpMethod.Get, uri);
                },
                first,
                client,
                NullLogger.Instance,
                allowPrivateTargets: true,
                validateHop: (previous, current) =>
                {
                    if (current == redirected)
                    {
                        throw new InvalidOperationException("cross-host redirect");
                    }
                }));

        Assert.Equal("cross-host redirect", ex.Message);
        Assert.True(redirectResponse.WasDisposed);
        Assert.Equal([first], factoryUris);
    }

    [Fact]
    public async Task SendWithValidatedRedirectsAsync_WhenRedirectOmitsLocation_DisposesResponse()
    {
        var first = new Uri("http://192.168.1.10:9696/start");
        var redirectResponse = new TrackingResponse(HttpStatusCode.Redirect);

        using var handler = new ScriptedHandler(redirectResponse);
        using var client = new HttpClient(handler);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() =>
            OutboundRequestSecurity.SendWithValidatedRedirectsAsync(
                uri => new HttpRequestMessage(HttpMethod.Get, uri),
                first,
                client,
                NullLogger.Instance,
                allowPrivateTargets: true));

        Assert.Contains("did not include a Location header", ex.Message, StringComparison.Ordinal);
        Assert.True(redirectResponse.WasDisposed);
    }

    [Fact]
    public async Task SendWithValidatedRedirectsAsync_WhenRedirectTargetIsBlocked_DisposesResponse()
    {
        var first = new Uri("http://192.168.1.10:9696/start");
        var redirectResponse = new TrackingResponse(HttpStatusCode.Redirect)
        {
            Headers = { Location = new Uri("ftp://192.168.1.10/next") }
        };

        using var handler = new ScriptedHandler(redirectResponse);
        using var client = new HttpClient(handler);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            OutboundRequestSecurity.SendWithValidatedRedirectsAsync(
                uri => new HttpRequestMessage(HttpMethod.Get, uri),
                first,
                client,
                NullLogger.Instance,
                allowPrivateTargets: true));

        Assert.Contains("Blocked redirect target", ex.Message, StringComparison.Ordinal);
        Assert.True(redirectResponse.WasDisposed);
    }

    [Fact]
    public async Task SendWithValidatedRedirectsAsync_WhenFinalUriIsBlocked_DisposesResponse()
    {
        var first = new Uri("http://192.168.1.10:9696/start");
        var okResponse = new TrackingResponse(HttpStatusCode.OK)
        {
            Content = new StringContent("ok"),
            RequestMessage = new HttpRequestMessage(
                HttpMethod.Get,
                new Uri("http://user:pass@192.168.1.10:9696/start"))
        };

        using var handler = new ScriptedHandler(okResponse);
        using var client = new HttpClient(handler);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            OutboundRequestSecurity.SendWithValidatedRedirectsAsync(
                uri => new HttpRequestMessage(HttpMethod.Get, uri),
                first,
                client,
                NullLogger.Instance,
                allowPrivateTargets: true));

        Assert.Contains("Blocked final outbound URL", ex.Message, StringComparison.Ordinal);
        Assert.True(okResponse.WasDisposed);
    }

    [Fact]
    public async Task SendWithValidatedRedirectsAsync_WhenNextHopDnsFails_DisposesPreviousResponse()
    {
        var first = new Uri("http://8.8.8.8/start");
        var dnsFailUri = new Uri("http://no-such-host.invalid/next");
        var redirectResponse = new TrackingResponse(HttpStatusCode.Redirect)
        {
            Headers = { Location = dnsFailUri }
        };
        var factoryUris = new List<Uri>();

        using var handler = new ScriptedHandler(redirectResponse);
        using var client = new HttpClient(handler);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            OutboundRequestSecurity.SendWithValidatedRedirectsAsync(
                uri =>
                {
                    factoryUris.Add(uri);
                    return new HttpRequestMessage(HttpMethod.Get, uri);
                },
                first,
                client,
                NullLogger.Instance,
                allowPrivateTargets: false));

        Assert.Contains("DNS", ex.Message, StringComparison.Ordinal);
        Assert.True(redirectResponse.WasDisposed);
        Assert.Equal([first], factoryUris);
    }

    private sealed class TrackingResponse : HttpResponseMessage
    {
        public TrackingResponse(HttpStatusCode statusCode)
            : base(statusCode)
        {
        }

        public bool WasDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            WasDisposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class ScriptedHandler : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses;

        public ScriptedHandler(params HttpResponseMessage[] responses)
        {
            _responses = new Queue<HttpResponseMessage>(responses);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_responses.Count == 0)
            {
                throw new InvalidOperationException($"Unexpected request to {request.RequestUri}");
            }

            return Task.FromResult(_responses.Dequeue());
        }
    }
}
