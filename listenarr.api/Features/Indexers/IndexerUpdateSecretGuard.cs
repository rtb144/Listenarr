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
        public const string ApiKeyReentryMessage =
            "Re-enter the API key. The indexer URL or implementation changed, so the stored key cannot be kept.";

        public const string MamIdReentryMessage =
            "Re-enter the mam_id. The indexer URL or implementation changed, so the stored secret cannot be kept.";

        public const string AdditionalSecretsReentryMessage =
            "Re-enter the indexer secrets. The indexer URL or implementation changed, so stored secrets cannot be kept.";

        /// <summary>
        /// Rejects an Update that would keep a stored secret while pointing the
        /// indexer at a different endpoint or implementation.
        ///
        /// Keeping the DB key in that case pairs it with a URL the caller chose.
        /// The next search or Test then sends the real secret to that destination.
        /// Equivalence uses the same rule as TestDraft:
        /// <see cref="IndexerDraftSecretMerger.MatchesStoredIndexer"/>.
        ///
        /// A <c>REDACTED</c> API key, a <c>REDACTED</c> mam_id/cookie/token field,
        /// or AdditionalSettings that is null, empty, or the whole-string
        /// <c>REDACTED</c> (all of which make
        /// <see cref="ApiResponseRedactor.MergeAdditionalSettings"/> keep stored
        /// secrets) is rejected when the destination changed. Empty per-field
        /// values still clear; a newly typed secret is saved.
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

            if (!ApiResponseRedactor.MergeWouldPreserveStoredSecrets(
                    stored.AdditionalSettings,
                    incoming.AdditionalSettings))
            {
                return false;
            }

            message = IncomingMamIdIsRedacted(incoming.AdditionalSettings)
                      || StoredHasMamId(stored.AdditionalSettings)
                ? MamIdReentryMessage
                : AdditionalSecretsReentryMessage;
            return true;
        }

        private static bool IncomingMamIdIsRedacted(string? additionalSettings)
        {
            return TryReadMamId(additionalSettings, out var mamId)
                   && ApiResponseRedactor.IsRedactedSentinel(mamId);
        }

        private static bool StoredHasMamId(string? additionalSettings)
        {
            return TryReadMamId(additionalSettings, out var mamId)
                   && !string.IsNullOrWhiteSpace(mamId)
                   && !ApiResponseRedactor.IsRedactedSentinel(mamId);
        }

        private static bool TryReadMamId(string? additionalSettings, out string? mamId)
        {
            mamId = null;
            if (string.IsNullOrWhiteSpace(additionalSettings)
                || ApiResponseRedactor.IsRedactedSentinel(additionalSettings))
            {
                return false;
            }

            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(additionalSettings);
                if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object
                    || !doc.RootElement.TryGetProperty("mam_id", out var mam)
                    || mam.ValueKind != System.Text.Json.JsonValueKind.String)
                {
                    return false;
                }

                mamId = mam.GetString();
                return true;
            }
            catch (System.Text.Json.JsonException)
            {
                return false;
            }
        }
    }
}
