using System.ComponentModel.DataAnnotations;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Contracts;

namespace Eelarveanaluutik.Api.Services;

public class TransactionService(ITransactionRepository transactions, ICategoryRepository categories) : ITransactionService
{
    public async Task<PageResult<TransactionDto>> ListAsync(Guid userId, TransactionQuery query, CancellationToken cancellationToken = default)
    {
        Validate(query);
        var result = await transactions.ListForUserAsync(userId, query, cancellationToken);
        return new PageResult<TransactionDto>(result.Items.Select(ToDto).ToList(), result.TotalCount, result.Page, result.PageSize);
    }

    public async Task<TransactionDto> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        ToDto(await transactions.GetForUserAsync(userId, id, cancellationToken) ?? throw new RecordNotFoundException());

    public async Task<TransactionDto> CreateAsync(Guid userId, TransactionRequest request, CancellationToken cancellationToken = default)
    {
        Validate(request);
        var category = await GetCategoryAsync(userId, request.CategoryId, cancellationToken);
        var transaction = new Transaction { UserId = userId };
        Apply(transaction, request, category);
        await transactions.AddAsync(transaction, cancellationToken);
        return ToDto(transaction);
    }

    public async Task<TransactionDto> UpdateAsync(Guid userId, Guid id, TransactionRequest request, CancellationToken cancellationToken = default)
    {
        var transaction = await transactions.GetForUserAsync(userId, id, cancellationToken) ?? throw new RecordNotFoundException();
        Validate(request);
        var category = await GetCategoryAsync(userId, request.CategoryId, cancellationToken);
        Apply(transaction, request, category);
        await transactions.UpdateAsync(transaction, cancellationToken);
        return ToDto(transaction);
    }

    public async Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var transaction = await transactions.GetForUserAsync(userId, id, cancellationToken) ?? throw new RecordNotFoundException();
        await transactions.DeleteAsync(transaction, cancellationToken);
    }

    private async Task<Category> GetCategoryAsync(Guid userId, Guid categoryId, CancellationToken cancellationToken) =>
        await categories.GetForUserAsync(userId, categoryId, cancellationToken) ?? throw new RequestValidationException(
            new Dictionary<string, string[]> { [nameof(TransactionRequest.CategoryId)] = ["Choose one of your categories."] });

    private static void Apply(Transaction transaction, TransactionRequest request, Category category)
    {
        transaction.CategoryId = category.Id;
        transaction.Category = category;
        transaction.Amount = request.Amount;
        transaction.Type = Enum.Parse<TransactionType>(request.Type);
        transaction.Date = request.Date;
        transaction.Description = request.Description.Trim();
    }

    private static void Validate(object request)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, validateAllProperties: true))
        {
            var fields = errors.SelectMany(error => error.MemberNames.Select(member => (member, message: error.ErrorMessage ?? "Invalid value.")))
                .GroupBy(x => x.member).ToDictionary(x => x.Key, x => x.Select(y => y.message).ToArray());
            throw new RequestValidationException(fields);
        }
    }

    private static TransactionDto ToDto(Transaction transaction) => new(transaction.Id, transaction.CategoryId,
        transaction.Category.Name, transaction.Amount, transaction.Type.ToString(), transaction.Date, transaction.Description);
}
