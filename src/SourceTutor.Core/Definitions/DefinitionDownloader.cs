using System.Net.Http;
using System.Security.Cryptography;
using System.Text;

namespace SourceTutor.Core.Definitions;

/// <summary>公式ドキュメントを取ってくる役。テストで差し替えられるように切り出してある。</summary>
public interface IDefinitionDownloader
{
    Task<string> DownloadAsync(string url, CancellationToken cancellationToken = default);
}

/// <summary>HTTPS で Microsoft 公式のドキュメントを取得する。</summary>
public sealed class HttpDefinitionDownloader : IDefinitionDownloader, IDisposable
{
    private readonly HttpClient _client;

    public HttpDefinitionDownloader(int timeoutSeconds = 60, string? userAgent = null)
    {
        _client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 5, 600)),
        };

        // 相手に何が取りに来ているか分かるように名乗る（GitHub は User-Agent 無しを弾くことがある）
        _client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent ?? "SourceTutor/1.0 (+definition-updater)");
    }

    public async Task<string> DownloadAsync(string url, CancellationToken cancellationToken = default)
    {
        using var response = await _client.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    public void Dispose() => _client.Dispose();

    /// <summary>取得した本文のハッシュ。前回と同じなら中身は変わっていない。</summary>
    public static string ComputeHash(string content) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content ?? string.Empty))).ToLowerInvariant();
}
