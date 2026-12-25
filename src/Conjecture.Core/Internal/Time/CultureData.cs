// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Globalization;

namespace Conjecture.Internal;

internal static class CultureData
{
    private static readonly ConcurrentDictionary<Type, CultureInfo[]> Cache = new();

    internal static CultureInfo[] NonGregorian { get; } = Find(static calendar => calendar != typeof(GregorianCalendar));

    internal static CultureInfo[] ByCalendar(Type calendarType)
    {
        return Cache.GetOrAdd(calendarType, static type => Find(calendar => calendar == type));
    }

    private static CultureInfo[] Find(Func<Type, bool> isMatch)
    {
        return [.. CultureInfo.GetCultures(CultureTypes.SpecificCultures).Where(culture => isMatch(culture.Calendar.GetType()))];
    }
}
