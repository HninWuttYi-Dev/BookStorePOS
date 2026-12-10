using System;
using BookStorePOS.Database.AppDbContextModels;
using BookStorePOS.Shared.Models.Book;
using BookStorePOS.Shared.Models.Common;

namespace BookStorePOS.Domain.Features.Book;

public sealed class BookValidationPolicy
{
    public Result<BookModel> ValidateCreateBook(BookCreateRequestModel request)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            return Result<BookModel>.ValidationError("Title is required.");

        if ((!request.AuthorId.HasValue || request.AuthorId.Value <= 0) && string.IsNullOrWhiteSpace(request.Author))
            return Result<BookModel>.ValidationError("Author is required.");

        if ((!request.GenreId.HasValue || request.GenreId.Value <= 0) && string.IsNullOrWhiteSpace(request.Genre))
            return Result<BookModel>.ValidationError("Genre is required.");

        if (request.Price <= 0)
            return Result<BookModel>.ValidationError("Price must be greater than 0.");

        if (request.StockQuantity < 0)
            return Result<BookModel>.ValidationError("StockQuantity cannot be negative.");

        if (request.ReorderLevel < 0)
            return Result<BookModel>.ValidationError("ReorderLevel cannot be negative.");

        if (request.PublishDate.HasValue && request.PublishDate.Value.Date > DateTime.Today)
            return Result<BookModel>.ValidationError("Publication Date cannot be in the future.");

        var isbnResult = ValidateIsbnFormat<BookModel>(request.Isbn);
        if (!isbnResult.IsSuccess)
            return isbnResult;

        return Result<BookModel>.Success(default!);
    }

    public Result<BookModel> ValidateUpdateBook(BookPatchRequestModel request)
    {
        if (request.Title is not null && string.IsNullOrWhiteSpace(request.Title))
            return Result<BookModel>.ValidationError("Title cannot be empty.");

        return Result<BookModel>.Success(default!);
    }

    public Result<BookModel> ValidateDeleteBook(TblBook? book, bool hasPendingOrders, bool hasActiveStock)
    {
        if (book is null)
            return Result<BookModel>.NotFound("Book is not found");

        if (book.IsDeleted)
            return Result<BookModel>.Conflict("Book is already deleted.");

        if (hasPendingOrders)
            return Result<BookModel>.Conflict("Cannot delete book because there are pending customer orders containing this book. Please fulfill, complete, or cancel the pending orders first.");

        if (hasActiveStock)
            return Result<BookModel>.Conflict("Cannot delete book because there is still available stock in inventory. Please adjust or write off remaining stock before deleting.");

        return Result<BookModel>.Success(default!);
    }

    public Result<BookEditionModel> ValidateCreateEdition(BookEditionCreateRequestModel request)
    {
        if (string.IsNullOrWhiteSpace(request.EditionName))
            return Result<BookEditionModel>.ValidationError("Edition Name is required.");

        if (request.Price <= 0)
            return Result<BookEditionModel>.ValidationError("Price must be greater than 0.");

        if (request.StockQuantity < 0)
            return Result<BookEditionModel>.ValidationError("StockQuantity cannot be negative.");

        if (request.ReorderLevel < 0)
            return Result<BookEditionModel>.ValidationError("ReorderLevel cannot be negative.");

        if (request.PublishDate.HasValue && request.PublishDate.Value.Date > DateTime.Today)
            return Result<BookEditionModel>.ValidationError("Publication Date cannot be in the future.");

        var isbnResult = ValidateIsbnFormat<BookEditionModel>(request.Isbn);
        if (!isbnResult.IsSuccess)
            return isbnResult;

        return Result<BookEditionModel>.Success(default!);
    }

    public Result<BookEditionModel> ValidateUpdateEdition(BookEditionPatchRequestModel request)
    {
        if (request.EditionName is not null && string.IsNullOrWhiteSpace(request.EditionName))
            return Result<BookEditionModel>.ValidationError("Edition Name cannot be empty.");

        if (request.Price <= 0)
            return Result<BookEditionModel>.ValidationError("Price must be greater than 0.");

        if (request.StockQuantity < 0)
            return Result<BookEditionModel>.ValidationError("StockQuantity cannot be negative.");

        if (request.ReorderLevel < 0)
            return Result<BookEditionModel>.ValidationError("ReorderLevel cannot be negative.");

        if (request.PublishDate.HasValue && request.PublishDate.Value.Date > DateTime.Today)
            return Result<BookEditionModel>.ValidationError("Publication Date cannot be in the future.");

        var isbnResult = ValidateIsbnFormat<BookEditionModel>(request.Isbn);
        if (!isbnResult.IsSuccess)
            return isbnResult;

        return Result<BookEditionModel>.Success(default!);
    }

    public Result<BookEditionModel> ValidateDeleteEdition(TblBookEdition? edition, bool hasPendingOrders)
    {
        if (edition is null)
            return Result<BookEditionModel>.NotFound("Book edition not found.");

        if (edition.IsDeleted)
            return Result<BookEditionModel>.Conflict("Book edition is already deleted.");

        if (hasPendingOrders)
            return Result<BookEditionModel>.Conflict("Cannot delete edition because there are pending customer orders containing this edition. Please fulfill or cancel the pending orders first.");

        if (edition.StockQuantity > 0)
            return Result<BookEditionModel>.Conflict($"Cannot delete edition because there is still available stock ({edition.StockQuantity} items) in inventory. Please adjust stock to 0 before deleting.");

        return Result<BookEditionModel>.Success(default!);
    }

    private static Result<T> ValidateIsbnFormat<T>(string? rawIsbn)
    {
        if (string.IsNullOrWhiteSpace(rawIsbn))
            return Result<T>.Success(default!);

        var digits = rawIsbn.Replace("-", "").Replace(" ", "");
        if (digits.Length != 10 && digits.Length != 13)
            return Result<T>.ValidationError("ISBN must be 10 or 13 digits.");

        return Result<T>.Success(default!);
    }
}
