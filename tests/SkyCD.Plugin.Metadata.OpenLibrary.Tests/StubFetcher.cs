using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Metadata.OpenLibrary.Sources;

namespace SkyCD.Plugin.Metadata.OpenLibrary.Tests;

/// <summary>A canned web fetcher: it records requested URLs and returns fixed bodies or raises failures.</summary>
internal sealed class StubFetcher : IWebFetcher
{
    private readonly Func<string, string?> handler;

    public StubFetcher(Func<string, string?> handler) => this.handler = handler;

    public StubFetcher(string body) : this(_ => body)
    {
    }

    public List<string> Requested { get; } = [];

    public Task<string> GetStringAsync(string url, CancellationToken cancellationToken)
    {
        Requested.Add(url);
        cancellationToken.ThrowIfCancellationRequested();
        var body = handler(url);
        if (body is null) throw new HttpRequestException($"stub returned no content for {url}");
        return Task.FromResult(body);
    }
}
