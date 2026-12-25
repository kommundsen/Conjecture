// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Text.RegularExpressions;

using Conjecture.Core.Internal;

namespace Conjecture.Core;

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
    public static Strategy<string> Matching(string pattern, RegexGenOptions? options = null)
    {
        var regex = GetOrAddRegex(pattern);
        return Matching(regex, options);
    }

    /// <summary>Returns a strategy that generates strings matching <paramref name="regex"/>.</summary>
    public static Strategy<string> Matching(Regex regex, RegexGenOptions? options = null)
    {
        var effectiveOptions = options ?? new();
        var root = RegexParser.Parse(regex.ToString(), regex.Options);
        return new MatchingStrategy(root, regex, regex.Options, effectiveOptions);
    }

    /// <summary>Returns a strategy that generates strings that do not match <paramref name="pattern"/>.</summary>
    public static Strategy<string> NotMatching(string pattern, RegexGenOptions? options = null)
    {
        var regex = GetOrAddRegex(pattern);
        return NotMatching(regex, options);
    }

    /// <summary>Returns a strategy that generates strings that do not match <paramref name="regex"/>.</summary>
    public static Strategy<string> NotMatching(Regex regex, RegexGenOptions? options = null)
    {
        return new NotMatchingStrategy(regex, regex.ToString(), options);
    }

    /// <summary>Returns a strategy that generates strings that may trigger ReDoS for <paramref name="pattern"/>.</summary>
    public static Strategy<string> ReDoSHunter(string pattern, int maxMatchMs = 5)
        => ReDoSHunter(GetOrAddRegex(pattern), maxMatchMs);

    /// <summary>Returns a strategy that generates strings that may trigger ReDoS for <paramref name="regex"/>.</summary>
    public static Strategy<string> ReDoSHunter(Regex regex, int maxMatchMs = 5)
    {
        if (regex.Options.HasFlag(RegexOptions.NonBacktracking))
        {
            return Matching(regex).WithLabel("redos:non-backtracking");
        }

        var root = RegexParser.Parse(regex.ToString(), regex.Options);
        return new ReDoSHunterStrategy(root, regex, maxMatchMs);
    }
#pragma warning restore RS0026

    /// <summary>Returns a strategy that generates strings matching <see cref="KnownRegex.Email"/>.</summary>
    public static Strategy<string> Email() => Matching(KnownRegex.Email);

    /// <summary>Returns a strategy that generates strings that do not match <see cref="KnownRegex.Email"/>.</summary>
    public static Strategy<string> NotEmail() => NotMatching(KnownRegex.Email);

    /// <summary>Returns a strategy that generates strings matching <see cref="KnownRegex.Url"/>.</summary>
    public static Strategy<string> Url() => Matching(KnownRegex.Url);

    /// <summary>Returns a strategy that generates strings that do not match <see cref="KnownRegex.Url"/>.</summary>
    public static Strategy<string> NotUrl() => NotMatching(KnownRegex.Url);

    /// <summary>Returns a strategy that generates strings matching <see cref="KnownRegex.Uuid"/>.</summary>
    public static Strategy<string> Uuid() => Matching(KnownRegex.Uuid);

    /// <summary>Returns a strategy that generates strings that do not match <see cref="KnownRegex.Uuid"/>.</summary>
    public static Strategy<string> NotUuid() => NotMatching(KnownRegex.Uuid);

    /// <summary>Returns a strategy that generates strings matching <see cref="KnownRegex.IsoDate"/>.</summary>
    public static Strategy<string> IsoDate() => Matching(KnownRegex.IsoDate);

    /// <summary>Returns a strategy that generates strings that do not match <see cref="KnownRegex.IsoDate"/>.</summary>
    public static Strategy<string> NotIsoDate() => NotMatching(KnownRegex.IsoDate);

    /// <summary>Returns a strategy that generates strings matching <see cref="KnownRegex.CreditCard"/>.</summary>
    public static Strategy<string> CreditCard() => Matching(KnownRegex.CreditCard);

    /// <summary>Returns a strategy that generates strings that do not match <see cref="KnownRegex.CreditCard"/>.</summary>
    public static Strategy<string> NotCreditCard() => NotMatching(KnownRegex.CreditCard);

    /// <summary>Returns a strategy that generates strings matching <see cref="KnownRegex.Ipv4"/>.</summary>
    public static Strategy<string> Ipv4() => Matching(KnownRegex.Ipv4);

    /// <summary>Returns a strategy that generates strings matching <see cref="KnownRegex.Ipv6"/>.</summary>
    public static Strategy<string> Ipv6() => Matching(KnownRegex.Ipv6);

    /// <summary>Returns a strategy that generates strings matching <see cref="KnownRegex.Date"/>.</summary>
    public static Strategy<string> Date() => Matching(KnownRegex.Date);

    /// <summary>Returns a strategy that generates strings matching <see cref="KnownRegex.Time"/>.</summary>
    public static Strategy<string> Time() => Matching(KnownRegex.Time);

    private static Regex GetOrAddRegex(string pattern)
    {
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