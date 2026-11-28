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

namespace Listenarr.Tests.Features.Api.Features.Indexers;

[Trait("Name", "IndexerUrlNormalizerTests")]
[Trait("Category", "IndexersController")]
public sealed class IndexerUrlNormalizerTests : BaseTests
{
    [Fact]
    public void AreEquivalentEndpoints_PathCaseDifference_IsNotEquivalent()
    {
        Assert.False(IndexerUrlNormalizer.AreEquivalentEndpoints(
            "https://example.org/Trusted",
            "https://example.org/trusted"));
    }

    [Fact]
    public void AreEquivalentEndpoints_HostCaseDifference_IsEquivalent()
    {
        Assert.True(IndexerUrlNormalizer.AreEquivalentEndpoints(
            "https://Example.ORG/Trusted",
            "https://example.org/Trusted"));
    }
}
