using System;
using System.Collections.Generic;
using System.IO;

namespace Guts.Domain.GamificationAggregate;

public sealed record SolutionFileContent(string FilePath, string Content);

public static class SolutionCodeDeltaCalculator
{
    public static int CalculateMeaningfulLocDelta(
        IReadOnlyCollection<SolutionFileContent> baselineFiles,
        IReadOnlyCollection<SolutionFileContent> completionFiles)
    {
        if (completionFiles == null || completionFiles.Count == 0)
        {
            return 0;
        }

        Dictionary<string, Dictionary<string, int>> baselineByPath = BuildLineCountsByPath(baselineFiles);
        Dictionary<string, Dictionary<string, int>> completionByPath = BuildLineCountsByPath(completionFiles);

        int delta = 0;
        foreach (KeyValuePair<string, Dictionary<string, int>> entry in completionByPath)
        {
            baselineByPath.TryGetValue(entry.Key, out Dictionary<string, int> baselineCounts);
            delta += CountAddedLineOccurrences(baselineCounts, entry.Value);
        }

        return delta;
    }

    public static IReadOnlyList<string> ExtractMeaningfulLines(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return [];
        }

        var meaningfulLines = new List<string>();
        using var reader = new StringReader(content);
        while (reader.ReadLine() is { } line)
        {
            string trimmed = line.Trim();
            if (IsMeaningfulLine(trimmed))
            {
                meaningfulLines.Add(trimmed);
            }
        }

        return meaningfulLines;
    }

    private static Dictionary<string, Dictionary<string, int>> BuildLineCountsByPath(
        IReadOnlyCollection<SolutionFileContent> files)
    {
        var map = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        if (files == null || files.Count == 0)
        {
            return map;
        }

        foreach (SolutionFileContent file in files)
        {
            if (file == null)
            {
                continue;
            }

            string normalizedPath = NormalizePath(file.FilePath);
            if (string.IsNullOrEmpty(normalizedPath))
            {
                continue;
            }

            map[normalizedPath] = CountLineFrequencies(ExtractMeaningfulLines(file.Content));
        }

        return map;
    }

    private static Dictionary<string, int> CountLineFrequencies(IReadOnlyList<string> lines)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (string line in lines)
        {
            counts.TryGetValue(line, out int existing);
            counts[line] = existing + 1;
        }

        return counts;
    }

    private static int CountAddedLineOccurrences(
        Dictionary<string, int> baselineCounts,
        Dictionary<string, int> completionCounts)
    {
        int added = 0;
        foreach (KeyValuePair<string, int> entry in completionCounts)
        {
            int baselineCount = 0;
            if (baselineCounts != null)
            {
                baselineCounts.TryGetValue(entry.Key, out baselineCount);
            }

            if (entry.Value > baselineCount)
            {
                added += entry.Value - baselineCount;
            }
        }

        return added;
    }

    private static string NormalizePath(string path)
    {
        return string.IsNullOrWhiteSpace(path)
            ? string.Empty
            : path.Trim().Replace('\\', '/');
    }

    private static bool IsMeaningfulLine(string trimmedLine)
    {
        return trimmedLine.Length > 0 && trimmedLine is not ("{" or "}");
    }
}
