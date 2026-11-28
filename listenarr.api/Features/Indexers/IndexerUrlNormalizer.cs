/*
 * Listenarr - Audiobook Management System
 * Copyright (C) 2024-2026 Listenarr Contributors
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Affero General Public License as published
 * by the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 */

using System.Text.RegularExpressions;

namespace Listenarr.Api.Features.Indexers
{
    internal static class IndexerUrlNormalizer
    {
        /// <summary>
        /// Normalize indexer URL by removing duplicate or trailing '/api' segments and ensuring a scheme.
        /// </summary>
        public static string NormalizeIndexerUrl(string? rawUrl)
        {
            if (string.IsNullOrWhiteSpace(rawUrl)) return rawUrl ?? string.Empty;

            var url = rawUrl.Trim();

            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                url = "https://" + url;
            }

            while (url.Contains("/api/api", StringComparison.OrdinalIgnoreCase))
            {
                url = url.Replace("/api/api", "/api", StringComparison.OrdinalIgnoreCase);
            }

            var prowlarrProxyPattern = @"/((api/v\d+(?:\.\d+)?/indexer/\d+)|\d+)/api$";
            if (url.EndsWith("/api", StringComparison.OrdinalIgnoreCase) &&
                !Regex.IsMatch(url, prowlarrProxyPattern, RegexOptions.IgnoreCase))
            {
                url = url.Substring(0, url.Length - 4);
            }

            return url.TrimEnd('/');
        }

        /// <summary>
        /// Compare indexer endpoints by scheme, host, port, and path.
        /// Scheme and host are compared case-insensitively; path is compared
        /// case-sensitively because HTTP routing can distinguish /Trusted from /trusted.
        /// Trailing slashes are ignored. Query strings are ignored.
        /// </summary>
        public static bool AreEquivalentEndpoints(string? left, string? right)
        {
            if (!TryGetEndpoint(left, out var leftUri) || !TryGetEndpoint(right, out var rightUri))
            {
                return string.Equals(
                    left?.Trim().TrimEnd('/'),
                    right?.Trim().TrimEnd('/'),
                    StringComparison.Ordinal);
            }

            return string.Equals(leftUri.Scheme, rightUri.Scheme, StringComparison.OrdinalIgnoreCase)
                   && string.Equals(leftUri.Host, rightUri.Host, StringComparison.OrdinalIgnoreCase)
                   && leftUri.Port == rightUri.Port
                   && string.Equals(
                       leftUri.AbsolutePath.TrimEnd('/'),
                       rightUri.AbsolutePath.TrimEnd('/'),
                       StringComparison.Ordinal);
        }

        private static bool TryGetEndpoint(string? rawUrl, out Uri uri)
        {
            uri = null!;
            if (string.IsNullOrWhiteSpace(rawUrl))
            {
                return false;
            }

            var url = rawUrl.Trim();
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                url = "https://" + url;
            }

            return Uri.TryCreate(url, UriKind.Absolute, out uri!);
        }
    }
}
