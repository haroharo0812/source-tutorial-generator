using System.Security.Cryptography;
using System.Text;
using SourceTutor.Core.Models;

namespace SourceTutor.Core.Analysis;

/// <summary>
/// 指定フォルダの配下をたどってソースファイルを読み込む。
/// bin / obj / .git などは既定で飛ばす。読み込んだ内容はそのまま保持して、後の解析と手順書生成に使う。
/// </summary>
public sealed class SourceScanner
{
    private readonly ScanOptions _options;

    public SourceScanner(ScanOptions? options = null)
    {
        _options = options ?? new ScanOptions();
    }

    /// <summary>1 フォルダを走査する。</summary>
    public ScanResult Scan(string rootPath, IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
        {
            throw new ArgumentException("フォルダーを指定してください。", nameof(rootPath));
        }

        var root = Path.GetFullPath(rootPath);
        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException($"フォルダーが見つかりません: {root}");
        }

        var result = new ScanResult { RootPath = root };
        result.Log("INFO", "スキャン", $"開始: {root}");

        var maxBytes = (long)Math.Max(1, _options.MaxFileKilobytes) * 1024;
        Walk(root, root, result, maxBytes, progress, cancellationToken);

        result.Files.Sort((a, b) => string.Compare(a.RelativePath, b.RelativePath, StringComparison.OrdinalIgnoreCase));
        result.Log("INFO", "スキャン",
            $"完了: {result.Files.Count} ファイル / {result.TotalLines:N0} 行 / 除外フォルダー {result.SkippedDirectoryCount} 件");
        return result;
    }

    private void Walk(string root, string currentDirectory, ScanResult result, long maxBytes,
        IProgress<string>? progress, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string[] files;
        string[] directories;
        try
        {
            files = Directory.GetFiles(currentDirectory);
            directories = Directory.GetDirectories(currentDirectory);
        }
        catch (Exception ex)
        {
            result.Log("WARN", "スキャン", $"読み取れないフォルダーを飛ばしました: {currentDirectory} ({ex.Message})");
            return;
        }

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var extension = Path.GetExtension(file);
            if (!_options.IsIncludedExtension(extension))
            {
                result.SkippedFileCount++;
                continue;
            }

            try
            {
                var info = new FileInfo(file);
                var relative = Path.GetRelativePath(root, file).Replace('/', '\\');
                var record = new SourceFileRecord
                {
                    RelativePath = relative,
                    FileName = Path.GetFileName(file),
                    Extension = extension.ToLowerInvariant(),
                    Language = FileClassifier.DetectLanguage(extension),
                    ByteSize = info.Length,
                };

                if (info.Length > maxBytes)
                {
                    record.Content = string.Empty;
                    record.Summary = $"サイズが {info.Length / 1024:N0} KB のため本文は保存していません。";
                    result.Log("WARN", "スキャン", $"大きすぎるため本文を保存しませんでした: {relative}");
                }
                else
                {
                    var text = ReadAllTextDetectEncoding(file);
                    record.Content = text;
                    record.LineCount = CodeMasker.SplitLines(text).Length;
                    record.Sha256 = ComputeSha256(text);
                }

                result.Files.Add(record);
                progress?.Report(relative);
            }
            catch (Exception ex)
            {
                result.Log("WARN", "スキャン", $"読み取りに失敗しました: {file} ({ex.Message})");
            }
        }

        foreach (var directory in directories)
        {
            var name = Path.GetFileName(directory);
            if (_options.IsExcludedDirectory(name))
            {
                result.SkippedDirectoryCount++;
                continue;
            }

            Walk(root, directory, result, maxBytes, progress, cancellationToken);
        }
    }

    /// <summary>BOM があればそれに従い、無ければ UTF-8 として読む（日本語コメントが化けないように）。</summary>
    internal static string ReadAllTextDetectEncoding(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        }

        // BOM 無し。UTF-8 として解釈できなければ Shift_JIS(CP932) で読み直す
        var strict = new UTF8Encoding(false, throwOnInvalidBytes: true);
        try
        {
            return strict.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            try
            {
                return Encoding.GetEncoding(932).GetString(bytes);
            }
            catch (Exception)
            {
                return Encoding.UTF8.GetString(bytes);
            }
        }
    }

    internal static string ComputeSha256(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }
}
