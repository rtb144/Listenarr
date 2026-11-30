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
    internal static class IndexerUpdateSecretGuard
    {
        public const string DestinationChangedSuffix =
            "The indexer URL or implementation changed, so the stored secret cannot be kept.";

        /// <summary>
        /// Rejects an Update that would keep a stored secret while pointing the
        /// indexer at a different endpoint or implementation.
        ///
        /// Keeping the DB key in that case pairs it with a URL the caller chose.
        /// Equivalence uses <see cref="IndexerDraftSecretMerger.MatchesStoredIndexer"/>.
        /// See rtb144/Listenarr#2.
        /// </summary>
        public static bool TryRejectRedactedSecretOnDestinationChange(
            Indexer stored,
            Indexer incoming,
            out string message)
        {
            message = string.Empty;
            if (IndexerDraftSecretMerger.MatchesStoredIndexer(incoming, stored))
            {
                return false;
            }

            var names = new List<string>();
            if (WouldKeepStoredApiKey(stored, incoming))
            {
                names.Add("API key");
            }

            names.AddRange(ApiResponseRedactor.GetPreservedSecretNames(
                stored.AdditionalSettings,
                incoming.AdditionalSettings));

            if (names.Count == 0)
            {
                return false;
            }

            message = $"Re-enter the {string.Join(", ", names.Distinct(StringComparer.Ordinal))}. {DestinationChangedSuffix}";
            return true;
        }

        /// <summary>
        /// REDACTED or whitespace-only incoming keys are keep-sentinels (same as the
        /// frontend <c>isUnchangedSecret</c> trim). Empty still means clear.
        /// Do not reject when nothing usable is stored (for example a MAM row).
        /// </summary>
        private static bool WouldKeepStoredApiKey(Indexer stored, Indexer incoming)
        {
            if (!HasUsableStoredApiKey(stored.ApiKey))
            {
                return false;
            }

            return ApiResponseRedactor.IsRedactedSentinel(incoming.ApiKey)
                   || IsWhitespaceOnly(incoming.ApiKey);
        }

        private static bool HasUsableStoredApiKey(string? storedApiKey)
            => !string.IsNullOrWhiteSpace(storedApiKey)
               && !ApiResponseRedactor.IsRedactedSentinel(storedApiKey);

        private static bool IsWhitespaceOnly(string? value)
            => !string.IsNullOrEmpty(value) && string.IsNullOrWhiteSpace(value);
    }
}
