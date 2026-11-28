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
            if (!DraftMatchesStoredIndexer(indexer, existing))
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

        private static bool DraftMatchesStoredIndexer(Indexer draft, Indexer stored)
        {
            return IndexerUrlNormalizer.AreEquivalentEndpoints(draft.Url, stored.Url)
                   && string.Equals(
                       (draft.Implementation ?? string.Empty).Trim(),
                       (stored.Implementation ?? string.Empty).Trim(),
                       StringComparison.OrdinalIgnoreCase);
        }
    }
}
