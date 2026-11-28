using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Guts.Application.Dtos;
using Guts.Common;

namespace Guts.Application.Services;

public class SolutionFileService : ISolutionFileService
{
    private static readonly char[] UnsafeSegmentChars = [':', '*', '?', '"', '<', '>', '|', '/', '\\'];

    public async Task<byte[]> CreateZipFromFiles(IReadOnlyList<SolutionDto> solutions)
    {
        await using var memoryStream = new MemoryStream();

        using (var zipArchive = new ZipArchive(memoryStream, ZipArchiveMode.Create, true))
        {
            foreach (var solution in solutions)
            {
                string safeWriterFolder = SanitizeWriterName(solution.WriterName, solution.WriterId);
                foreach (var solutionFile in solution.SolutionFiles)
                {
                    string safeRelativePath = SanitizeRelativeFilePath(solutionFile.FilePath);
                    string entryName = $"{safeWriterFolder}/{safeRelativePath}";
                    var entry = zipArchive.CreateEntry(entryName);
                    await using Stream entryStream = await entry.OpenAsync();
                    await using StreamWriter writer = new StreamWriter(entryStream);
                    await writer.WriteAsync(solutionFile.Content);
                }
            }
        }

        memoryStream.Position = 0;
        return memoryStream.ToArray();
    }

    private static string SanitizeWriterName(string writerName, int writerId)
    {
        string sanitized = SanitizeSingleSegment(writerName);
        return string.IsNullOrEmpty(sanitized) ? $"Writer_{writerId}" : sanitized;
    }

    private static string SanitizeRelativeFilePath(string filePath)
    {
        Contracts.Require(!string.IsNullOrWhiteSpace(filePath), "Solution file path cannot be empty.");

        string[] rawSegments = filePath.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        var safeSegments = new List<string>(rawSegments.Length);

        foreach (string rawSegment in rawSegments)
        {
            string trimmed = rawSegment.Trim();
            if (trimmed == "." || trimmed == "..")
            {
                continue;
            }

            string sanitized = SanitizeSingleSegment(trimmed);
            if (!string.IsNullOrEmpty(sanitized))
            {
                safeSegments.Add(sanitized);
            }
        }

        Contracts.Require(safeSegments.Count > 0, "Solution file path contains no valid path segments.");
        return string.Join('/', safeSegments);
    }

    private static string SanitizeSingleSegment(string segment)
    {
        if (string.IsNullOrWhiteSpace(segment))
        {
            return string.Empty;
        }

        char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
        var builder = new StringBuilder(segment.Length);
        foreach (char c in segment.Trim())
        {
            if (char.IsControl(c) || Array.IndexOf(invalidFileNameChars, c) >= 0 || Array.IndexOf(UnsafeSegmentChars, c) >= 0)
            {
                builder.Append('_');
            }
            else
            {
                builder.Append(c);
            }
        }

        string cleaned = builder.ToString().Trim().Trim('.');
        while (cleaned.Contains("..", StringComparison.Ordinal))
        {
            cleaned = cleaned.Replace("..", "_", StringComparison.Ordinal);
        }

        return cleaned.Trim('_').Length == 0 ? string.Empty : cleaned;
    }
}