using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using MsrPlayer.Models;

namespace MsrPlayer.Services;

public class LyricService
{
    /// <summary>
    /// Matches one timestamp tag: [mm:ss], [mm:ss.xx] or [mm:ss.xxx].
    /// A line may carry several tags; each tag produces a lyric line.
    /// </summary>
    private static readonly Regex TimeTagRegex =
        new Regex(@"\[(\d{1,3}):(\d{2})(?:\.(\d{1,3}))?\]", RegexOptions.Compiled);

    public List<LyricLine> ParseLrc(string lrcContent)
    {
        var lines = new List<LyricLine>();

        if (string.IsNullOrEmpty(lrcContent))
        {
            return lines;
        }

        foreach (var rawLine in lrcContent.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var matches = TimeTagRegex.Matches(line);
            if (matches.Count == 0)
            {
                continue;
            }

            // The text is everything after the last timestamp tag on the line.
            var last = matches[matches.Count - 1];
            var text = line.Substring(last.Index + last.Length).Trim();

            if (string.IsNullOrEmpty(text) || IsMetadata(text))
            {
                continue;
            }

            foreach (Match match in matches)
            {
                lines.Add(new LyricLine { Time = ParseTimestamp(match), Text = text });
            }
        }

        lines.Sort((a, b) => a.Time.CompareTo(b.Time));
        return RemoveDuplicates(lines);
    }

    private static TimeSpan ParseTimestamp(Match match)
    {
        var minutes = int.Parse(match.Groups[1].Value);
        var seconds = int.Parse(match.Groups[2].Value);

        var fractionText = match.Groups[3].Value;
        var fraction = fractionText.Length == 0 ? 0 : int.Parse(fractionText);
        var milliseconds = fractionText.Length switch
        {
            0 => 0,
            1 => fraction * 100,
            2 => fraction * 10,
            _ => fraction
        };

        return TimeSpan.FromMinutes(minutes) + TimeSpan.FromSeconds(seconds) + TimeSpan.FromMilliseconds(milliseconds);
    }

    private static bool IsMetadata(string text)
    {
        return text.StartsWith("ti:", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("ar:", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("al:", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("by:", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Repeated tags can produce identical entries; keep one per (time, text).
    /// </summary>
    private static List<LyricLine> RemoveDuplicates(List<LyricLine> sortedLines)
    {
        var unique = new List<LyricLine>(sortedLines.Count);

        foreach (var line in sortedLines)
        {
            if (unique.Count == 0)
            {
                unique.Add(line);
                continue;
            }

            var previous = unique[unique.Count - 1];
            if (previous.Time != line.Time || previous.Text != line.Text)
            {
                unique.Add(line);
            }
        }

        return unique;
    }

    /// <summary>
    /// Returns the index of the last line whose timestamp is &lt;= currentTime,
    /// 0 before the first line and -1 when there are no lyrics. Lyrics are
    /// sorted by time, so a binary search is enough.
    /// </summary>
    public int GetCurrentLyricIndex(List<LyricLine> lyrics, TimeSpan currentTime)
    {
        if (lyrics == null || lyrics.Count == 0)
        {
            return -1;
        }

        if (currentTime < lyrics[0].Time)
        {
            return 0;
        }

        var low = 0;
        var high = lyrics.Count - 1;
        var result = 0;

        while (low <= high)
        {
            var mid = (low + high) / 2;
            if (lyrics[mid].Time <= currentTime)
            {
                result = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return result;
    }
}
