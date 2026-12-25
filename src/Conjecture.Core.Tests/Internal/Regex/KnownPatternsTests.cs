// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class KnownPatternsTests
{
    private const ulong Seed = 42UL;
    private const int SampleSize = 50;

    // ── Email ─────────────────────────────────────────────────────────────────

    [Fact]
    public void Email_AllSamplesMatchEmailRegex()
    {
        var samples = Strategy.EmailAddressStrings().WithSeed(Seed).Sample(SampleSize);
        Assert.All(samples, s => Assert.Matches(KnownRegex.Email, s));
    }

    [Fact]
    public void NotEmail_NoSampleMatchesEmailRegex()
    {
        var samples = Strategy.NotMatching(KnownRegex.Email).WithSeed(Seed).Sample(SampleSize);
        Assert.All(samples, s => Assert.DoesNotMatch(KnownRegex.Email, s));
    }

    // ── Url ───────────────────────────────────────────────────────────────────

    [Fact]
    public void Url_AllSamplesMatchUrlRegex()
    {
        var samples = Strategy.UrlStrings().WithSeed(Seed).Sample(SampleSize);
        Assert.All(samples, s => Assert.Matches(KnownRegex.Url, s));
    }

    [Fact]
    public void NotUrl_NoSampleMatchesUrlRegex()
    {
        var samples = Strategy.NotMatching(KnownRegex.Url).WithSeed(Seed).Sample(SampleSize);
        Assert.All(samples, s => Assert.DoesNotMatch(KnownRegex.Url, s));
    }

    // ── Guid ──────────────────────────────────────────────────────────────────

    [Fact]
    public void Guid_AllSamplesMatchGuidRegex()
    {
        var samples = Strategy.GuidStrings().WithSeed(Seed).Sample(SampleSize);
        Assert.All(samples, s => Assert.Matches(KnownRegex.Guid, s));
    }

    [Fact]
    public void NotGuid_NoSampleMatchesGuidRegex()
    {
        var samples = Strategy.NotMatching(KnownRegex.Guid).WithSeed(Seed).Sample(SampleSize);
        Assert.All(samples, s => Assert.DoesNotMatch(KnownRegex.Guid, s));
    }

    [Fact]
    public void NotDate_NoSampleMatchesDateRegex()
    {
        var samples = Strategy.NotMatching(KnownRegex.Date).WithSeed(Seed).Sample(SampleSize);
        Assert.All(samples, s => Assert.DoesNotMatch(KnownRegex.Date, s));
    }

    // ── CreditCard ────────────────────────────────────────────────────────────

    [Fact]
    public void CreditCard_AllSamplesMatchCreditCardRegex()
    {
        var samples = Strategy.CreditCardStrings().WithSeed(Seed).Sample(SampleSize);
        Assert.All(samples, s => Assert.Matches(KnownRegex.CreditCard, s));
    }

    [Fact]
    public void NotCreditCard_NoSampleMatchesCreditCardRegex()
    {
        var samples = Strategy.NotMatching(KnownRegex.CreditCard).WithSeed(Seed).Sample(SampleSize);
        Assert.All(samples, s => Assert.DoesNotMatch(KnownRegex.CreditCard, s));
    }

    // ── IPv4 ──────────────────────────────────────────────────────────────────

    [Fact]
    public void IPv4_AllSamplesMatchIPv4Regex()
    {
        var samples = Strategy.IPv4Strings().WithSeed(Seed).Sample(SampleSize);
        Assert.All(samples, s => Assert.Matches(KnownRegex.IPv4, s));
    }

    [Theory]
    [InlineData("0.0.0.0")]
    [InlineData("255.255.255.255")]
    [InlineData("192.168.1.1")]
    [InlineData("10.0.0.1")]
    public void IPv4_KnownValidAddresses_MatchRegex(string address)
    {
        Assert.Matches(KnownRegex.IPv4, address);
    }

    [Theory]
    [InlineData("256.0.0.1")]
    [InlineData("192.168.1")]
    [InlineData("not-an-ip")]
    [InlineData("192.168.1.1.1")]
    public void IPv4_KnownInvalidAddresses_DoNotMatchRegex(string address)
    {
        Assert.DoesNotMatch(KnownRegex.IPv4, address);
    }

    // ── IPv6 ──────────────────────────────────────────────────────────────────

    [Fact]
    public void IPv6_AllSamplesMatchIPv6Regex()
    {
        var samples = Strategy.IPv6Strings().WithSeed(Seed).Sample(SampleSize);
        Assert.All(samples, s => Assert.Matches(KnownRegex.IPv6, s));
    }

    [Theory]
    [InlineData("2001:0db8:85a3:0000:0000:8a2e:0370:7334")]
    [InlineData("::1")]
    [InlineData("::")]
    [InlineData("fe80::1")]
    public void IPv6_KnownValidAddresses_MatchRegex(string address)
    {
        Assert.Matches(KnownRegex.IPv6, address);
    }

    [Theory]
    [InlineData("2001:db8::85a3::8a2e")]
    [InlineData("gggg::1")]
    [InlineData("not-an-ipv6")]
    public void IPv6_KnownInvalidAddresses_DoNotMatchRegex(string address)
    {
        Assert.DoesNotMatch(KnownRegex.IPv6, address);
    }

    // ── Date ──────────────────────────────────────────────────────────────────

    [Fact]
    public void Date_AllSamplesMatchDateRegex()
    {
        var samples = Strategy.DateStrings().WithSeed(Seed).Sample(SampleSize);
        Assert.All(samples, s => Assert.Matches(KnownRegex.Date, s));
    }

    [Theory]
    [InlineData("2024-01-01")]
    [InlineData("2000-12-31")]
    [InlineData("1970-06-15")]
    public void Date_KnownValidDates_MatchRegex(string date)
    {
        Assert.Matches(KnownRegex.Date, date);
    }

    [Theory]
    [InlineData("2024-1-1")]
    [InlineData("24-01-01")]
    [InlineData("2024/01/01")]
    [InlineData("2024-13-01")]
    [InlineData("not-a-date")]
    public void Date_KnownInvalidDates_DoNotMatchRegex(string date)
    {
        Assert.DoesNotMatch(KnownRegex.Date, date);
    }

    // ── Time ──────────────────────────────────────────────────────────────────

    [Fact]
    public void Time_AllSamplesMatchTimeRegex()
    {
        var samples = Strategy.TimeStrings().WithSeed(Seed).Sample(SampleSize);
        Assert.All(samples, s => Assert.Matches(KnownRegex.Time, s));
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("23:59:59")]
    [InlineData("12:30:45")]
    public void Time_KnownValidTimes_MatchRegex(string time)
    {
        Assert.Matches(KnownRegex.Time, time);
    }

    [Theory]
    [InlineData("24:00:00")]
    [InlineData("12:60:00")]
    [InlineData("12:30")]
    [InlineData("not-a-time")]
    public void Time_KnownInvalidTimes_DoNotMatchRegex(string time)
    {
        Assert.DoesNotMatch(KnownRegex.Time, time);
    }
}