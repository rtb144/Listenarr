/*
 * Listenarr - Audiobook Management System
 * Copyright (C) 2024-2026 Listenarr Contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Affero General Public License as published
 * by the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 */

using System.Text.Json;

namespace Listenarr.Api.Features.Indexers
{
    internal static class IndexerUpdateSecretGuard
    {
        public const string ApiKeyReentryMessage =
            "Re-enter the API key. The indexer URL or implementation changed, so the stored key cannot be kept.";

        public const string MamIdReentryMessage =
            "Re-enter the mam_id. The indexer URL or implementation changed, so the stored secret cannot be kept.";

        /// <summary>
        /// Rejects an Update that would keep a stored secret (the form sent the
        /// <c>REDACTED</c> sentinel) while pointing the indexer at a different
        /// endpoint or implementation.
        ///
        /// Keeping the DB key in that case pairs it with a URL the caller chose.
        /// The next search or Test then sends the real secret to that destination.
        /// Equivalence uses the same rule as TestDraft:
        /// <see cref="IndexerDraftSecretMerger.MatchesStoredIndexer"/>.
        /// Empty incoming secrets still clear; a newly typed secret is saved.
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

            if (ApiResponseRedactor.IsRedactedSentinel(incoming.ApiKey))
            {
                message = ApiKeyReentryMessage;
                return true;
            }

            if (IncomingMamIdIsRedacted(incoming.AdditionalSettings))
            {
                message = MamIdReentryMessage;
                return true;
            }

            return false;
        }

        private static bool IncomingMamIdIsRedacted(string? additionalSettings)
        {
            if (string.IsNullOrWhiteSpace(additionalSettings))
            {
                return false;
            }

            try
            {
                using var doc = JsonDocument.Parse(additionalSettings);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    return false;
                }

                return doc.RootElement.TryGetProperty("mam_id", out var mamId)
                       && mamId.ValueKind == JsonValueKind.String
                       && ApiResponseRedactor.IsRedactedSentinel(mamId.GetString());
            }
            catch (JsonException)
            {
                return false;
            }
        }
    }
}
