/*
 * Listenarr - Audiobook Management System
 * Copyright (C) 2024-2026 Listenarr Contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Affero General Public License as published
 * by the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 */

namespace Listenarr.Api.Features.Indexers
{
    internal static class IndexerDraftSecretMerger
    {
        public static async Task ApplyStoredSecretsAsync(Indexer indexer, IIndexerRepository repository)
        {
            if (indexer.Id == 0)
            {
                return;
            }

            var existing = await repository.GetByIdAsync(indexer.Id);
            if (existing == null)
            {
                return;
            }

            // Only reuse stored secrets when the caller is testing the same indexer
            // endpoint. A mismatched URL or implementation would send the saved key
            // to a host the caller chose.
            if (!MatchesStoredIndexer(indexer, existing))
            {
                return;
            }

            if (ApiResponseRedactor.IsUnchangedSecret(indexer.ApiKey))
            {
                indexer.ApiKey = existing.ApiKey;
            }

            indexer.AdditionalSettings = ApiResponseRedactor.MergeAdditionalSettings(
                existing.AdditionalSettings,
                indexer.AdditionalSettings,
                preserveEmptySensitiveSecrets: true);
        }

        /// <summary>
        /// True when <paramref name="incoming"/> targets the same secret destination as
        /// <paramref name="stored"/>: equivalent URL (scheme/host case-insensitive, path
        /// case-sensitive, trailing slashes ignored) and the same implementation.
        /// Reusing a stored API key or mam_id without this check would send the real
        /// secret to a URL the caller chose (Listenarrs/Listenarr issue tracking on the
        /// fork: rtb144/Listenarr#2).
        /// </summary>
        public static bool MatchesStoredIndexer(Indexer incoming, Indexer stored)
        {
            return IndexerUrlNormalizer.AreEquivalentEndpoints(incoming.Url, stored.Url)
                   && string.Equals(
                       (incoming.Implementation ?? string.Empty).Trim(),
                       (stored.Implementation ?? string.Empty).Trim(),
                       StringComparison.OrdinalIgnoreCase);
        }
    }
}
