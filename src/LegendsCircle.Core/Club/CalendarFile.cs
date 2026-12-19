using System.Globalization;
using System.Text;

namespace LegendsCircle.Core.Club;

/// <summary>One event as an iCalendar file (RFC 5545), for Google Calendar, Outlook and Apple Calendar.</summary>
public static class CalendarFile
{
    public const string ContentType = "text/calendar; charset=utf-8";

    private const int MaxLineBytes = 75;

    /// <param name="experience">An experience with a date. Times are written in UTC, so no time zone block is needed.</param>
    public static byte[] Create(Experience experience, string url, DateTimeOffset createdAt)
    {
        var starts = experience.StartsAtUtc ?? throw new ArgumentException("The experience has no date yet.", nameof(experience));
        var ends = starts.AddMinutes(experience.DurationMinutes ?? 0);
        var file = new StringBuilder();
        foreach (var line in new[]
        {
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//The Legends Circle//Experiences//EN",
            "METHOD:PUBLISH",
            "BEGIN:VEVENT",
            // The same id every time, so a second download updates the event instead of adding another.
            $"UID:{experience.Slug}@legends-circle",
            $"DTSTAMP:{Utc(createdAt.UtcDateTime)}",
            $"DTSTART:{Utc(starts)}",
            $"DTEND:{Utc(ends)}",
            $"SUMMARY:{Escape(experience.Title)}",
            $"LOCATION:{Escape($"{experience.Venue}, {experience.City}")}",
            $"DESCRIPTION:{Escape(experience.Summary)}",
            $"URL:{url}",
            "END:VEVENT",
            "END:VCALENDAR",
        })
        {
            AppendFolded(file, line);
        }

        return Encoding.UTF8.GetBytes(file.ToString());
    }

    private static string Utc(DateTime time) => time.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    private static string Escape(string text) => text
        .Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r", "").Replace("\n", "\\n");

    /// <summary>A line holds 75 bytes at most; the rest continues on a line that starts with a space.</summary>
    private static void AppendFolded(StringBuilder file, string line)
    {
        var bytes = 0;
        foreach (var rune in line.EnumerateRunes())
        {
            if (bytes + rune.Utf8SequenceLength > MaxLineBytes)
            {
                file.Append("\r\n ");
                bytes = 1;
            }

            file.Append(rune.ToString());
            bytes += rune.Utf8SequenceLength;
        }

        file.Append("\r\n");
    }
}
