namespace ZZApp.Domain;

public sealed record PossessionSnapshot(DateTime Date, decimal Quantity, decimal TotalPrice, decimal Worth);
