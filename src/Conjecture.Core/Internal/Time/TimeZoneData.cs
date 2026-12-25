// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>A fixed list of time zones, so that a seed gives the same zone on every machine.</summary>
internal static class TimeZoneData
{
    // UTC first, because strategies shrink toward the first value.
    private static readonly string[] Candidates =
    [
        "UTC", "America/New_York", "America/Chicago", "America/Denver", "America/Los_Angeles",
        "America/Sao_Paulo", "Europe/London", "Europe/Paris", "Europe/Berlin",
        "Europe/Moscow", "Asia/Tokyo", "Asia/Shanghai", "Asia/Kolkata", "Asia/Dubai",
        "Australia/Sydney", "Pacific/Auckland", "Pacific/Honolulu",
        "Africa/Johannesburg",
        "America/St_Johns", // UTC-3:30
        "Asia/Kathmandu", // UTC+5:45
        "Australia/Lord_Howe", // daylight saving time of 30 minutes
    ];

    internal static TimeZoneInfo[] Zones { get; } = [.. FindZones()];

    internal static string[] IanaIds { get; } = [.. Zones.Select(static zone => zone.Id)];

    internal static TimeZoneInfo[] DstZones { get; } = [.. Zones.Where(static zone => ZoneTransitions.Of(zone).Length > 0)];

    internal static string[] DstIanaIds { get; } = [.. DstZones.Select(static zone => zone.Id)];

    internal static string[] WindowsIds { get; } = [.. FindWindowsIds().Distinct()];

    private static IEnumerable<TimeZoneInfo> FindZones()
    {
        foreach (var id in Candidates)
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
            {
                yield return zone;
            }
        }
    }

    private static IEnumerable<string> FindWindowsIds()
    {
        foreach (var ianaId in IanaIds)
        {
            if (TimeZoneInfo.TryConvertIanaIdToWindowsId(ianaId, out var windowsId)
                && windowsId != ianaId
                && TimeZoneInfo.TryFindSystemTimeZoneById(windowsId, out _)) // some hosts lack legacy zones
            {
                yield return windowsId;
            }
        }
    }
}
