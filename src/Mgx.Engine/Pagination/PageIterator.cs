using System.Runtime.CompilerServices;
using System.Text.Json;
using Mgx.Engine.Http;

namespace Mgx.Engine.Pagination;

/// <summary>
/// State for resuming a previously interrupted pagination stream.
/// Constructed by the consumer from a loaded <see cref="PaginationCheckpoint"/>.
/// </summary>
public sealed record ResumeState(string NextLink, int SkipOnFirstPage, long ItemsAlreadyCollected);

/// <summary>Information about a completed page, passed to the consumer via callback.</summary>
public sealed record PageCompletedInfo(string? NextPageUrl);

/// <summary>
/// Streaming page iterator that follows @odata.nextLink and yields items
/// via IAsyncEnumerable for immediate pipeline output. Does not perform
/// checkpoint I/O. The consumer owns checkpoint lifecycle.
/// </summary>
public sealed class PageIterator
{
    private readonly ResilientGraphClient _client;

    /// <summary>
    /// Intune filters per page, so matches can follow many empty pages. Bounds endless paging only.
    /// </summary>
    internal const int MaxConsecutiveEmptyPages = 1000;

    public PageIterator(ResilientGraphClient client)
    {
        _client = client;
    }

    /// <summary>
    /// Stream items and also capture @odata.count from the first page, when it was requested
    /// with $count=true. Supports resume via optional <paramref name="resume"/> state.
    /// Fires <paramref name="onPageComplete"/> after each page is fully yielded.
    /// </summary>
    /// <remarks>
    /// SkipOnFirstPage skips positionally, which assumes Graph returns the same page content on
    /// re-fetch. Items added or deleted between crash and resume can therefore be duplicated or
    /// missed. This is inherent to skiptoken pagination, which has no idempotency token.
    /// </remarks>
    public async IAsyncEnumerable<JsonElement> StreamAllWithCountAsync(
        string initialUrl,
        int maxItems,
        Action<long>? onCount,
        Dictionary<string, string>? headers = null,
        ResumeState? resume = null,
        Action<PageCompletedInfo>? onPageComplete = null,
        Action<string>? onDeltaLink = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var expectedHost = new Uri(initialUrl);
        string? nextLink = resume?.NextLink ?? initialUrl;
        long totalYielded = resume?.ItemsAlreadyCollected ?? 0;
        int skipOnFirstPage = resume?.SkipOnFirstPage ?? 0;
        bool isFirstPage = true;
        bool countCaptured = !RequestsCount(initialUrl);
        int consecutiveEmptyPages = 0;
        var seenNextLinks = new HashSet<string>(StringComparer.Ordinal) { nextLink };

        while (nextLink != null)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var page = await _client.GetCollectionPageAsync(nextLink, cancellationToken, headers);

            if (!countCaptured && page.Count.HasValue)
            {
                onCount?.Invoke(page.Count.Value);
                countCaptured = true;
            }

            // Capture deltaLink from the final page of a delta query response.
            // Validated against expectedHost before surfacing. A refused link is dropped, not
            // thrown: every item has already been delivered by this point, the token simply
            // does not advance, and the next sync repeats the enumeration - unlike a refused
            // nextLink, where continuing silently would hand back a partial collection. Say
            // so, or the caller reports "no delta token received" and misdiagnoses it.
            if (page.DeltaLink != null)
            {
                var validatedDelta = NextLinkValidator.Validate(page.DeltaLink, expectedHost);
                if (validatedDelta != null)
                    onDeltaLink?.Invoke(validatedDelta);
                else if (onDeltaLink != null)
                    _client.EnqueueWarning(
                        "The service returned an @odata.deltaLink that failed validation, so the delta "
                        + "token was not saved. Following it could send the access token to another "
                        + "host. The next sync will repeat this enumeration from the previous token.");
            }

            if (page.Value.Length == 0)
            {
                consecutiveEmptyPages++;
                if (consecutiveEmptyPages >= MaxConsecutiveEmptyPages)
                    break;
            }
            else
            {
                consecutiveEmptyPages = 0;
            }

            int skippedOnPage = 0;
            foreach (var item in page.Value)
            {
                if (isFirstPage && skippedOnPage < skipOnFirstPage)
                {
                    skippedOnPage++;
                    continue;
                }

                yield return item;
                totalYielded++;

                if (maxItems > 0 && totalYielded >= maxItems)
                    yield break;
            }

            nextLink = NextLinkValidator.ValidateOrThrow(page.NextLink, expectedHost);
            if (nextLink != null && !seenNextLinks.Add(nextLink) && page.Value.Length == 0)
            {
                _client.EnqueueWarning(
                    "Paging stopped: an empty page repeated an @odata.nextLink.");
                break;
            }
            isFirstPage = false;

            onPageComplete?.Invoke(new PageCompletedInfo(nextLink));
        }
    }

    /// <summary>
    /// Intune rejects $count=true but still returns @odata.count on every page. That value holds
    /// the items the service read for the page before its filter ran, not the collection total.
    /// </summary>
    internal static bool RequestsCount(string url)
    {
        var queryStart = url.IndexOf('?');
        if (queryStart < 0)
            return false;

        foreach (var option in url[(queryStart + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = option.Split('=', 2);
            if (pair.Length == 2
                && string.Equals(Uri.UnescapeDataString(pair[0]), "$count", StringComparison.OrdinalIgnoreCase)
                && string.Equals(Uri.UnescapeDataString(pair[1]), "true", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
