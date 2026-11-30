using System.Globalization;
using Eelarveanaluutik.Api.Models;
using Eelarveanaluutik.Api.Repositories;
using Eelarveanaluutik.Api.Services;
using Eelarveanaluutik.Contracts;
using Moq;

namespace Eelarveanaluutik.Tests;

public class TransactionServiceTests
{
    [Fact]
    public async Task CreateUsesTheOwnerAndAcceptsDecimalAmountsInEstonianCulture()
    {
        var owner = Guid.NewGuid();
        var category = new Category { UserId = owner, Name = "Food" };
        var categories = new Mock<ICategoryRepository>();
        var transactions = new Mock<ITransactionRepository>();
        categories.Setup(x => x.GetForUserAsync(owner, category.Id, It.IsAny<CancellationToken>())).ReturnsAsync(category);
        Transaction? saved = null;
        transactions.Setup(x => x.AddAsync(It.IsAny<Transaction>(), It.IsAny<CancellationToken>()))
            .Callback<Transaction, CancellationToken>((value, _) => saved = value).Returns(Task.CompletedTask);
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("et-EE");
            var result = await new TransactionService(transactions.Object, categories.Object).CreateAsync(owner, Request(category.Id));
            Assert.NotNull(saved);
            Assert.Equal(owner, saved.UserId);
            Assert.Equal(12.50m, result.Amount);
            Assert.Equal("Food", result.CategoryName);
            Assert.Equal("Groceries", result.Description);
            Assert.Equal(TransactionType.Expense, saved.Type);
        }
        finally { CultureInfo.CurrentCulture = previousCulture; }
    }

    [Fact]
    public async Task UpdateRejectsAnUnownedTransactionBeforeLookingUpItsCategory()
    {
        var categories = new Mock<ICategoryRepository>(MockBehavior.Strict);
        var transactions = new Mock<ITransactionRepository>();
        var service = new TransactionService(transactions.Object, categories.Object);
        await Assert.ThrowsAsync<RecordNotFoundException>(() => service.UpdateAsync(Guid.NewGuid(), Guid.NewGuid(), Request(Guid.NewGuid())));
        transactions.Verify(x => x.UpdateAsync(It.IsAny<Transaction>(), It.IsAny<CancellationToken>()), Times.Never);
        categories.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task InvalidCategoryDoesNotChangeAnExistingTransaction()
    {
        var owner = Guid.NewGuid();
        var transaction = new Transaction { UserId = owner, Amount = 100m, Description = "Original" };
        var categories = new Mock<ICategoryRepository>();
        var transactions = new Mock<ITransactionRepository>();
        transactions.Setup(x => x.GetForUserAsync(owner, transaction.Id, It.IsAny<CancellationToken>())).ReturnsAsync(transaction);
        var service = new TransactionService(transactions.Object, categories.Object);
        var error = await Assert.ThrowsAsync<RequestValidationException>(() => service.UpdateAsync(owner, transaction.Id, Request(Guid.NewGuid())));
        Assert.True(error.Errors.ContainsKey("CategoryId"));
        Assert.Equal(100m, transaction.Amount);
        Assert.Equal("Original", transaction.Description);
        transactions.Verify(x => x.UpdateAsync(It.IsAny<Transaction>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static TransactionRequest Request(Guid categoryId) => new()
    {
        CategoryId = categoryId, Amount = 12.50m, Type = "Expense", Date = new DateOnly(2026, 11, 30), Description = " Groceries "
    };
}
