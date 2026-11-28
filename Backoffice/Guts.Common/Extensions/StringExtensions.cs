using System;
using System.IO;
using System.Linq;
using System.Text;

namespace Guts.Common.Extensions;

public static class StringExtensions
{
    public static string ToValidFilePath(this string input)
    {
        if (string.IsNullOrEmpty(input)) return "___";
        var fileNameBuilder = new StringBuilder(input.Trim());
        fileNameBuilder.Replace(' ', '_');
        foreach (char invalidChar in Path.GetInvalidPathChars())
        {
            fileNameBuilder.Replace(invalidChar, '_');
        }

        return fileNameBuilder.ToString();
    }

    private static readonly char[] UnsafePathCharacters = [':', '*', '?', '"', '<', '>', '|'];
    private static readonly char[] PathSeparators = ['/', '\\'];

    public static bool IsValidFilePath(this string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return false;

        if (Path.IsPathRooted(input) || input.StartsWith('/') || input.StartsWith('\\') || input.EndsWith('/') || input.EndsWith('\\'))
        {
            return false;
        }

        char[] invalidPathChars = Path.GetInvalidPathChars();
        if (input.Any(c => char.IsControl(c) || Array.IndexOf(invalidPathChars, c) >= 0 || Array.IndexOf(UnsafePathCharacters, c) >= 0))
        {
            return false;
        }

        string[] segments = input.Split(PathSeparators);
        return segments.All(segment => !string.IsNullOrWhiteSpace(segment) && segment != "." && segment != "..");
    }

    public static string TryConvertFromBase64(this string value)
    {
        if (value == null)
        {
            return string.Empty;
        }

        try
        {
            var bytes = Convert.FromBase64String(value);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (FormatException)
        {
            return value;
        }
    }
}