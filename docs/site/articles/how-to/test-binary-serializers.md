# How to test binary serializers and schema changes

Serializers such as MessagePack, MemoryPack and protobuf-net number the members of a type. A wrong or reused number doesn't fail to compile. It gives wrong data, often only when an old message meets new code.

The examples use MessagePack. The tests are the same for other serializers.

## Test a round trip

```csharp
[GenerateStrategy]
[MessagePackObject]
public partial record Customer(
    [property: Key(0)] int Id,
    [property: Key(1)] string Name,
    [property: Key(2)] DateTime Created);

public class CustomerSerializerTests
{
    [PropertyTest]
    public void Customer_SurvivesARoundTrip(Customer customer)
    {
        var bytes = MessagePackSerializer.Serialize(customer);

        Assert.Equal(customer, MessagePackSerializer.Deserialize<Customer>(bytes));
    }
}
```

Two `DateTime` values are equal when only their `Kind` differs, so this test doesn't notice that MessagePack returns every value as UTC. If the kind matters to your code, [test it separately](test-datetime-kind-safety.md).

## Test that new code reads old messages

Keep a copy of the old type in the test project, and write with one version what you read with the other:

```csharp
[MessagePackObject]
public record CustomerV1([property: Key(0)] int Id, [property: Key(1)] string Name);

public class CustomerVersionTests
{
    [PropertyTest]
    public void NewCode_ReadsOldMessages(int id, string name)
    {
        var bytes = MessagePackSerializer.Serialize(new CustomerV1(id, name));

        var customer = MessagePackSerializer.Deserialize<Customer>(bytes);

        Assert.Equal((id, name), (customer.Id, customer.Name));
        Assert.Equal(default, customer.Created);
    }

    [PropertyTest]
    public void OldCode_ReadsNewMessages(int id, string name, DateTime created)
    {
        var bytes = MessagePackSerializer.Serialize(new Customer(id, name, created));

        Assert.Equal(new CustomerV1(id, name), MessagePackSerializer.Deserialize<CustomerV1>(bytes));
    }
}
```

You need the second test when both versions run at the same time, as in a rolling update.

## Keep real messages from the old version

Both types above are compiled with the serializer of today. To notice a change in the serializer itself, save a few messages as files when you release a version, and read them in an ordinary test.
