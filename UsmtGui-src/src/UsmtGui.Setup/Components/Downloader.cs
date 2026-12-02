using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace UsmtGui.Setup.Components;

/// <summary>Downloads por HTTPS com progresso (usa o proxy configurado no Windows).</summary>
public static class Downloader
{
    private static readonly HttpClient Client = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, UseProxy = true })
        {
            Timeout = TimeSpan.FromMinutes(30),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("UsmtGui.Setup/1.0");
        return client;
    }

    public static async Task<string> GetStringAsync(string url, CancellationToken ct)
    {
        using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }

    public static async Task DownloadFileAsync(string url, string destination, string label, ISetupReporter reporter, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var partial = destination + ".part";

        using (var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
        {
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength;

            using var source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using var target = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);

            var buffer = new byte[81920];
            long received = 0;
            var lastReport = DateTime.MinValue;
            int read;
            while ((read = await source.ReadAsync(buffer, 0, buffer.Length, ct).ConfigureAwait(false)) > 0)
            {
                await target.WriteAsync(buffer, 0, read, ct).ConfigureAwait(false);
                received += read;

                if ((DateTime.UtcNow - lastReport).TotalMilliseconds < 200) continue;
                lastReport = DateTime.UtcNow;
                int? percent = total > 0 ? (int)(received * 100 / total.Value) : null;
                reporter.Progress(percent, $"{label}: {Mb(received)}" + (total > 0 ? $" de {Mb(total.Value)}" : string.Empty));
            }
        }

        if (File.Exists(destination)) File.Delete(destination);
        File.Move(partial, destination);
    }

    public static string Sha512(string path)
    {
        using var sha = SHA512.Create();
        using var stream = File.OpenRead(path);
        return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty).ToLowerInvariant();
    }

    public static string Mb(long bytes) => $"{bytes / 1024d / 1024d:0.0} MB";
}
