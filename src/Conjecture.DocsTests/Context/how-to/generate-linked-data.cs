public record ReportRow(int CustomerId, decimal Total);

public record Report(List<ReportRow> Rows)
{
    public static Report Create(Shop shop) => new([.. shop.Orders.Select(o => new ReportRow(o.CustomerId, o.Total))]);
}
