# Network strategies reference

Strategies for IP addresses, host names, URIs and email addresses. They are in `Conjecture.Core`.

## IP addresses

### `Strategy.IPAddresses`

```csharp
Strategy<IPAddress> Strategy.IPAddresses(IPAddressKind kind = IPAddressKind.Both)
```

```csharp
[Flags]
public enum IPAddressKind { IPv4 = 1, IPv6 = 2, Both = IPv4 | IPv6 }
```

Generates any address. `Both` gives IPv4 and IPv6 equally often. Shrinks toward `0.0.0.0` or `::`.

```csharp
Strategy<IPAddress> any = Strategy.IPAddresses();                       // IPv4 or IPv6
Strategy<IPAddress> v4 = Strategy.IPAddresses(IPAddressKind.IPv4);        // IPv4 only
Strategy<IPAddress> v6 = Strategy.IPAddresses(IPAddressKind.IPv6);        // IPv6 only
```

### `Strategy.IPEndPoints`

```csharp
Strategy<IPEndPoint> Strategy.IPEndPoints(
    Strategy<IPAddress>? addresses = null,
    Strategy<int>? ports = null)
```

Combines an address and a port. By default, that is any address and any port from 0 to 65535. A port outside those limits throws an `ArgumentOutOfRangeException` when the test runs.

```csharp
Strategy<IPEndPoint> defaults = Strategy.IPEndPoints();
Strategy<IPEndPoint> highPorts = Strategy.IPEndPoints(
    ports: Strategy.Integers<int>(49152, 65535));
```

## Host names

### `Strategy.HostNameStrings`

```csharp
Strategy<string> Strategy.HostNameStrings(int minLabels = 1, int maxLabels = 3)
```

Generates names such as `x4.example.com`, with `minLabels` to `maxLabels` parts of lowercase letters and digits. The last part looks like a top-level domain: 2 to 6 letters. Shrinks toward the shortest name, such as `aa` or `a.aa`.

```csharp
Strategy<string> hosts = Strategy.HostNameStrings();           // 1..3 labels
Strategy<string> fqdns = Strategy.HostNameStrings(2, 4);       // 2..4 labels, so always a dot
```

`minLabels` must be 1 or more, and not above `maxLabels`. Otherwise you get an `ArgumentOutOfRangeException`.

## URIs

### `Strategy.Uris`

```csharp
Strategy<Uri> Strategy.Uris(
    UriKind kind = UriKind.Absolute,
    IReadOnlyList<string>? schemes = null)
```

Generates a URI with a scheme, a host name or IP address, sometimes a port, and 0 to 3 path segments. The schemes are `http` and `https`, unless you give others. An empty list throws an `ArgumentException`.

`UriKind.Relative` gives only the path, and `UriKind.RelativeOrAbsolute` gives both kinds.

```csharp
Strategy<Uri> webUris = Strategy.Uris();                              // absolute http/https
Strategy<Uri> wsUris = Strategy.Uris(schemes: ["ws", "wss"]);
Strategy<Uri> relative = Strategy.Uris(UriKind.Relative);
Strategy<Uri> mixed = Strategy.Uris(UriKind.RelativeOrAbsolute);
```

## Email addresses

### `Strategy.EmailAddresses`

```csharp
Strategy<MailAddress> Strategy.EmailAddresses()
```

Generates addresses that `MailAddress` accepts, such as `abc12@example.com`. Rare forms aren't included: quoted names, comments and international domain names.

### `Strategy.EmailAddressStrings`

```csharp
Strategy<string> Strategy.EmailAddressStrings()
```

The same addresses as strings.

```csharp
Strategy<MailAddress> typed = Strategy.EmailAddresses();
Strategy<string> strings = Strategy.EmailAddressStrings();
```

## Default strategies

A test parameter of one of these types, or `Strategy.For<T>()`, uses:

| Type | Resolves to |
| --- | --- |
| `IPAddress` | `Strategy.IPAddresses()` |
| `IPEndPoint` | `Strategy.IPEndPoints()` |
| `Uri` | `Strategy.Uris()` |
| `MailAddress` | `Strategy.EmailAddresses()` |

## See also

- [How to property-test network code](../how-to/property-test-network-code.md)
- [Strategies reference](strategies.md)
