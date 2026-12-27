# How to property-test network code

Use `Strategy.IPAddresses`, `Strategy.IPEndPoints`, `Strategy.Uris` and `Strategy.EmailAddresses` to test parsers, validators and filters. Parameters of the types `IPAddress`, `IPEndPoint`, `Uri` and `MailAddress` use them on their own.

## Property-test a URL parser

This method reads the host from an absolute URL:

```csharp
public static class UrlInspector
{
    public static string GetHost(string url)
    {
        string rest = url[(url.IndexOf("://") + 3)..];
        int end = rest.IndexOfAny([':', '/']);

        return end < 0 ? rest : rest[..end];
    }
}
```

The test compares it with .NET's own `Uri`. By default, the addresses are absolute and use `http` or `https`:

```csharp
using Conjecture;
using Xunit;

public class UrlInspectorTests
{
    [PropertyTest]
    public void GetHost_AgreesWithUri(Uri url)
    {
        Assert.Equal(url.Host, UrlInspector.GetHost(url.OriginalString));
    }
}
```

The test fails, and shows the kind of address that the method forgot:

```text
url = http://[::]/
Expected: "[::]"
Actual:   "["
```

To choose the kind of URL, write a method that returns the strategy, and name it in `[FromMethod]`:

```csharp
public class WebSocketUrlTests
{
    private static Strategy<Uri> WebSocketUrls()
    {
        return Strategy.Uris(schemes: ["ws", "wss"]);
    }

    [PropertyTest]
    public void GetHost_AgreesWithUri([FromMethod(nameof(WebSocketUrls))] Uri url)
    {
        Assert.Equal(url.Host, UrlInspector.GetHost(url.OriginalString));
    }
}
```

## Property-test an IP filter

This filter should find the private addresses that start with `10.`:

```csharp
using System.Net;

public static class IpFilter
{
    public static bool IsPrivate(IPAddress address)
    {
        byte[] bytes = address.GetAddressBytes();
        return bytes.Length == 4 && bytes[0] == 10;
    }
}
```

`Strategy.IPAddresses()` picks from all addresses, so a small range such as `10.0.0.0/8` or loopback comes up rarely. Mix in the addresses that matter to your code:

```csharp
using System.Net;
using Conjecture;
using Xunit;

public class IpFilterTests
{
    private static Strategy<IPAddress> Addresses()
    {
        Strategy<IPAddress> privateAddresses = Strategy
            .Arrays(Strategy.Integers<byte>(), minSize: 3, maxSize: 3)
            .Select(rest => new IPAddress([10, .. rest]));

        return privateAddresses | Strategy.IPAddresses(IPAddressKind.IPv4);
    }

    [PropertyTest]
    public void MappedAddress_IsPrivateToo([FromMethod(nameof(Addresses))] IPAddress address)
    {
        Assert.Equal(IpFilter.IsPrivate(address), IpFilter.IsPrivate(address.MapToIPv6()));
    }
}
```

The test fails for `10.0.0.0`: the filter lets private addresses through when they're written as IPv6, such as `::ffff:10.0.0.0`. Call `MapToIPv4()` first if `address.IsIPv4MappedToIPv6`.

## Property-test an email validator

`Strategy.EmailAddresses` gives a `MailAddress`, and `Strategy.EmailAddressStrings` gives the text of one. Your validator should accept all of them:

```csharp
[PropertyTest]
public void Validator_AcceptsOrdinaryAddresses(MailAddress address)
{
    Assert.True(EmailValidator.IsValid(address.Address));
}
```

Both make ordinary addresses only, without quoted names or comments. For texts that aren't an address, use `Strategy.NotMatching(KnownRegex.Email)`.

## See also

- [Network strategies reference](../reference/network-strategies.md)
- [How to reproduce a failure](reproduce-a-failure.md)
- [How to test a regex validator](test-regex-validator.md)
