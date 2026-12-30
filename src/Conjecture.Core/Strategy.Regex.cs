// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Text.RegularExpressions;

using Conjecture.Internal;

namespace Conjecture;

// Strings that match, or don't match, a regular expression.
public static partial class Strategy
{
    private const int RegexCacheCapacity = 256;

    // Cap-and-clear bounded cache: once the cap is reached, the whole dictionary is cleared.
    // Simple and allocation-free; true LRU is not required for this use case.
    private static readonly ConcurrentDictionary<string, Regex> RegexCache = new();

    // Matching(string) and Matching(Regex) are intentionally separate overloads; callers always
    // pass one or the other, so the 'ambiguous on optional parameter' warning does not apply.
#pragma warning disable RS0026 // multiple overloads with optional parameters
    /// <summary>Returns a strategy that generates strings matching <paramref name="pattern"/>.</summary>
    public static Strategy<string> Matching(string pattern, RegexStrategyOptions? options = null)
    {
        var regex = GetOrAddRegex(pattern);
        return Matching(regex, options);
    }

    /// <summary>Returns a strategy that generates strings matching <paramref name="regex"/>.</summary>
    public static Strategy<string> Matching(Regex regex, RegexStrategyOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(regex);

        // Most characters are far from ASCII, so without a strategy of its own a string with only ASCII would be rare.
        return options?.UnicodeCoverage == UnicodeCoverage.Full
            ? OneOf(Create(UnicodeCoverage.Ascii), Create(UnicodeCoverage.Full))
            : Create(UnicodeCoverage.Ascii);

        MatchingStrategy Create(UnicodeCoverage coverage)
        {
            return new(RegexParser.Parse(regex.ToString(), regex.Options, coverage), regex, regex.Options, coverage);
        }
    }

    /// <summary>Returns a strategy that generates strings that do not match <paramref name="pattern"/>.</summary>
    public static Strategy<string> NotMatching(string pattern, RegexStrategyOptions? options = null)
    {
        var regex = GetOrAddRegex(pattern);
        return NotMatching(regex, options);
    }

    /// <summary>Returns a strategy that generates strings that do not match <paramref name="regex"/>.</summary>
    public static Strategy<string> NotMatching(Regex regex, RegexStrategyOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(regex);
        return new NotMatchingStrategy(regex, options);
    }

    /// <summary>Returns a strategy that generates strings that may take very long to match against <paramref name="pattern"/>.</summary>
    public static Strategy<string> ReDoSStrings(string pattern, int maxMatchMilliseconds = 5)
    {
        return ReDoSStrings(GetOrAddRegex(pattern), maxMatchMilliseconds);
    }

    /// <summary>Returns a strategy that generates strings that may take very long to match against <paramref name="regex"/>.</summary>
    public static Strategy<string> ReDoSStrings(Regex regex, int maxMatchMilliseconds = 5)
    {
        ArgumentNullException.ThrowIfNull(regex);
        if (regex.Options.HasFlag(RegexOptions.NonBacktracking))
        {
            return Matching(regex).WithLabel("redos:non-backtracking");
        }

        var root = RegexParser.Parse(regex.ToString(), regex.Options);
        return new ReDoSStringStrategy(root, regex, maxMatchMilliseconds);
    }
#pragma warning restore RS0026

    /// <summary>Returns a strategy that generates HTTP and HTTPS addresses, such as <c>https://example.com/a</c>. They match <see cref="KnownRegex.Url"/>.</summary>
    public static Strategy<string> UrlStrings()
    {
        return Matching(KnownRegex.Url);
    }

    /// <summary>Returns a strategy that generates GUIDs in the format <c>xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx</c>. They match <see cref="KnownRegex.Guid"/>.</summary>
    public static Strategy<string> GuidStrings()
    {
        return Matching(KnownRegex.Guid);
    }

    /// <summary>Returns a strategy that generates IPv4 addresses, such as <c>192.0.2.1</c>. They match <see cref="KnownRegex.IPv4"/>.</summary>
    public static Strategy<string> IPv4Strings()
    {
        return Matching(KnownRegex.IPv4);
    }

    /// <summary>Returns a strategy that generates IPv6 addresses, in full or compressed form. They match <see cref="KnownRegex.IPv6"/>.</summary>
    public static Strategy<string> IPv6Strings()
    {
        return Matching(KnownRegex.IPv6);
    }

    /// <summary>Returns a strategy that generates dates in the format <c>YYYY-MM-DD</c>. The day can be too high for the month, such as February 30. They match <see cref="KnownRegex.Date"/>.</summary>
    public static Strategy<string> DateStrings()
    {
        return Matching(KnownRegex.Date);
    }

    /// <summary>Returns a strategy that generates times in the format <c>HH:MM:SS</c>. They match <see cref="KnownRegex.Time"/>.</summary>
    public static Strategy<string> TimeStrings()
    {
        return Matching(KnownRegex.Time);
    }

    /// <summary>Returns a strategy that generates credit card numbers with 16 digits. The check digit can be wrong. They match <see cref="KnownRegex.CreditCard"/>.</summary>
    public static Strategy<string> CreditCardStrings()
    {
        return Matching(KnownRegex.CreditCard);
    }

    private static Regex GetOrAddRegex(string pattern)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        return RegexCache.GetOrAdd(pattern, static p =>
        {
            if (RegexCache.Count >= RegexCacheCapacity)
            {
                RegexCache.Clear();
            }

            return new Regex(p);
        });
    }
}