/*
 * Listenarr - Audiobook Management System
 * Copyright (C) 2024-2026 Listenarr Contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Affero General Public License as published
 * by the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
 * GNU Affero General Public License for more details.
 *
 * You should have received a copy of the GNU Affero General Public License
 * along with this program. If not, see <https://www.gnu.org/licenses/>.
 */

namespace Listenarr.Api.Features.Prowlarr
{
    internal static class ProwlarrImportUrlPlanner
    {
        public static string BuildBaseUrl(string rawUrl, int? port)
        {
            var trimmed = rawUrl.Trim();
            if (!trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = "http://" + trimmed;
            }

            var builder = new UriBuilder(trimmed);
            if (port.HasValue && port.Value > 0)
            {
                builder.Port = port.Value;
            }

            return builder.Uri.ToString().TrimEnd('/');
        }

        public static string ResolveIndexerApiBaseUrl(string typedBaseUrl, Uri? finalUri, ILogger? logger = null)
        {
            var typed = typedBaseUrl.TrimEnd('/');
            if (finalUri == null)
            {
                return typed;
            }

            if (!TryGetBaseUrlFromIndexerApiUri(finalUri, out var discovered))
            {
                logger?.LogWarning(
                    "Prowlarr discovery URI {Uri} is not an indexer API path; using typed base {Base}",
                    LogRedaction.SanitizeUrl(finalUri.ToString()),
                    LogRedaction.SanitizeUrl(typed));
                return typed;
            }

            if (!CanFollowRedirect(typed, discovered, out var rejectReason))
            {
                logger?.LogWarning(
                    "Prowlarr discovery URI {Uri} rejected ({Reason}); using typed base {Base}",
                    LogRedaction.SanitizeUrl(discovered),
                    rejectReason,
                    LogRedaction.SanitizeUrl(typed));
                return typed;
            }

            return discovered;
        }

        public static bool TryGetBaseUrlFromIndexerApiUri(Uri uri, out string baseUrl)
        {
            baseUrl = string.Empty;
            if (!uri.IsAbsoluteUri)
            {
                return false;
            }

            // Use the already-escaped AbsolutePath. Unescaping then assigning to
            // UriBuilder.Path would decode %25 and re-escape, which can drop a
            // literal percent or double-encode %20.
            var path = uri.AbsolutePath.TrimEnd('/');
            const string suffix = "/api/v1/indexer";
            if (!path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var rootPath = path[..^suffix.Length];
            var origin = StripUserInfo(uri).GetLeftPart(UriPartial.Authority);
            baseUrl = string.IsNullOrEmpty(rootPath)
                ? origin.TrimEnd('/')
                : (origin + rootPath).TrimEnd('/');
            return true;
        }

        public static bool CanFollowRedirect(string typedBaseUrl, string candidateUrl, out string reason)
        {
            reason = string.Empty;
            if (!Uri.TryCreate(typedBaseUrl, UriKind.Absolute, out var typed)
                || !Uri.TryCreate(candidateUrl, UriKind.Absolute, out var candidate))
            {
                reason = "invalid URL";
                return false;
            }

            return CanFollowRedirect(typed, candidate, out reason);
        }

        public static bool CanFollowRedirect(Uri typedOrigin, Uri candidate, out string reason)
        {
            reason = string.Empty;
            if (!string.Equals(typedOrigin.Host, candidate.Host, StringComparison.OrdinalIgnoreCase))
            {
                reason = "cross-host redirect";
                return false;
            }

            var typedHttps = string.Equals(typedOrigin.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
            var typedHttp = string.Equals(typedOrigin.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);
            var candidateHttps = string.Equals(candidate.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
            var candidateHttp = string.Equals(candidate.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);

            if (typedHttps && candidateHttp)
            {
                reason = "scheme-downgrade redirect";
                return false;
            }

            // Same-host HTTP → HTTPS is allowed on any HTTPS port, not only 443
            // (for example :9696 → :443 or :8443). HTTPS → HTTP is never allowed.
            if (typedHttp && candidateHttps)
            {
                return true;
            }

            if (!string.Equals(typedOrigin.Scheme, candidate.Scheme, StringComparison.OrdinalIgnoreCase))
            {
                reason = "scheme-change redirect";
                return false;
            }

            if (typedOrigin.Port != candidate.Port)
            {
                reason = "port-change redirect";
                return false;
            }

            return true;
        }

        public static Uri StripUserInfo(Uri uri)
        {
            if (string.IsNullOrEmpty(uri.UserInfo))
            {
                return uri;
            }

            var builder = new UriBuilder(uri)
            {
                UserName = string.Empty,
                Password = string.Empty
            };
            return builder.Uri;
        }

        public static string BuildProxyUrl(string baseUrl, int indexerId)
        {
            var root = baseUrl.TrimEnd('/');
            return $"{root}/{indexerId}/api";
        }

        public static string NormalizeProxyUrl(string? rawUrl)
        {
            if (string.IsNullOrWhiteSpace(rawUrl)) return rawUrl ?? string.Empty;
            return rawUrl.Trim().TrimEnd('/');
        }
    }

    /// <summary>
    /// Thrown when a Prowlarr redirect hop is refused. <see cref="Exception.Message"/>
    /// is only the rejection reason (for example <c>cross-host redirect</c>), never a Location URL.
    /// </summary>
    internal sealed class ProwlarrRedirectRejectedException : InvalidOperationException
    {
        public ProwlarrRedirectRejectedException(string reason)
            : base(reason)
        {
        }
    }
}
