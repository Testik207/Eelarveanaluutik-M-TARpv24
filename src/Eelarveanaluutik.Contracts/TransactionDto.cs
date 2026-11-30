namespace Eelarveanaluutik.Contracts;

public record TransactionDto(Guid Id, Guid CategoryId, string CategoryName, decimal Amount, string Type, DateOnly Date, string Description);
