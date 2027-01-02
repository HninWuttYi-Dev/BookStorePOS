using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using BookStorePOS.Domain.Features.Book;
using BookStorePOS.Shared.Models.Book;
using BookStorePOS.Shared.Models.Common;
using BookStorePOS.WebApi.Filters;
using BookStorePOS.WebApi.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace BookStorePOS.WebApi.Controllers;

[Route("api/[controller]")]
[Authorize]
public class BookController : BaseController
{
    private readonly IBookService _bookService;
    private readonly ILogger<BookController> _logger;
    private readonly IFileStorageService _fileStorageService;
    private readonly IHubContext<NotificationHub> _hubContext;

    public BookController(
        IBookService bookService,
        ILogger<BookController> logger,
        IFileStorageService fileStorageService,
        IHubContext<NotificationHub> hubContext)
    {
        _bookService = bookService;
        _logger = logger;
        _fileStorageService = fileStorageService;
        _hubContext = hubContext;
    }

    private async Task BroadcastCatalogUpdatedAsync(string type, int bookId)
    {
        try
        {
            await _hubContext.Clients.Group("Customers").SendAsync("CatalogUpdated", new
            {
                type,
                bookId
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "BroadcastCatalogUpdatedAsync failed for {Type} {BookId}", type, bookId);
        }
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetBooksAsync([FromQuery] BookListRequestModel requestModel)
    {
        try
        {
            _logger.LogInformation("Get Books Async => Fetching all books");
            var response = await _bookService.GetBooksAsync(requestModel);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetBooksAsync => Exception occurred");
            return ExecuteResult(Result<List<BookModel>>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpGet("feed")]
    [AllowAnonymous]
    public async Task<IActionResult> GetBooksCursorAsync([FromQuery] BookCursorRequestModel requestModel)
    {
        try
        {
            _logger.LogInformation("Get Books Cursor Async => Fetching books with cursor {Cursor}", requestModel.Cursor);
            var response = await _bookService.GetBooksCursorAsync(requestModel);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetBooksCursorAsync => Exception occurred");
            return ExecuteResult(Result<List<BookModel>>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpGet("trending")]
    [AllowAnonymous]
    public async Task<IActionResult> GetTrendingBooksAsync([FromQuery] int days = 7, [FromQuery] int limit = 6)
    {
        try
        {
            _logger.LogInformation("Get Trending Books Async => Days: {Days}, Limit: {Limit}", days, limit);
            var response = await _bookService.GetTrendingBooksAsync(days, limit);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetTrendingBooksAsync => Exception occurred");
            return ExecuteResult(Result<List<BookModel>>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpGet("bestsellers")]
    [AllowAnonymous]
    public async Task<IActionResult> GetBestsellerBooksAsync([FromQuery] int days = 30, [FromQuery] int limit = 8)
    {
        try
        {
            _logger.LogInformation("Get Bestseller Books Async => Days: {Days}, Limit: {Limit}", days, limit);
            var response = await _bookService.GetBestsellerBooksAsync(days, limit);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetBestsellerBooksAsync => Exception occurred");
            return ExecuteResult(Result<List<BookModel>>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpGet("low-stock")]
    [Permission("Book.View")]
    public async Task<IActionResult> GetLowStockBooksAsync()
    {
        try
        {
            _logger.LogInformation("Get Low Stock Books Async => Fetching low stock books");
            var response = await _bookService.GetLowStockBooksAsync();
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetLowStockBooksAsync => Exception occurred");
            return ExecuteResult(Result<List<BookModel>>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpGet("{id}")]
    [AllowAnonymous]
    public async Task<IActionResult> GetBookByIdAsync(int id)
    {
        try
        {
            _logger.LogInformation("Get Book ById Async => Fetching book by Id {BookId}", id);
            var response = await _bookService.GetBookAsync(new BookByIdRequestModel { BookId = id });
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GetBookByIdAsync => Exception occurred");
            return ExecuteResult(Result<BookModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpPost]
    [Permission("Book.Create")]
    public async Task<IActionResult> CreateBookAsync([FromForm] BookCreateRequestModel requestModel, IFormFile? photo)
    {
        try
        {
            _logger.LogInformation("Create Book Async => Creating book");
        
            if (photo != null && photo.Length > 0)
            {
                var url = await _fileStorageService.UploadImageAsync(photo);
                if (url != null)
                {
                    requestModel.CoverImageUrl = url;
                }
            }

            var response = await _bookService.CreateBookAsync(requestModel);
            if (response.IsSuccess && response.Data != null)
            {
                await BroadcastCatalogUpdatedAsync("BookCreated", response.Data.BookId);
            }
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "CreateBookAsync => Exception occurred");
            return ExecuteResult(Result<BookModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpPatch("{id}")]
    [Permission("Book.Update")]
    public async Task<IActionResult> UpdateBookAsync(int id, [FromForm] BookPatchRequestModel requestModel, IFormFile? photo)
    {
        try
        {
            _logger.LogInformation("Update Book Async => Updating book {BookId}", id);
            requestModel.BookId = id;
        
            if (photo != null && photo.Length > 0)
            {
                var url = await _fileStorageService.UploadImageAsync(photo);
                if (url != null)
                {
                    requestModel.CoverImageUrl = url;
                }
            }

            var response = await _bookService.UpdateBookAsync(requestModel);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "UpdateBookAsync => Exception occurred");
            return ExecuteResult(Result<BookModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpDelete("{id}")]
    [Permission("Book.Delete")]
    public async Task<IActionResult> DeleteBookAsync(int id)
    {
        try
        {
            _logger.LogInformation("Delete Book Async => Deleting book {BookId}", id);
            var response = await _bookService.DeleteBookAsync(new BookDeleteRequestModel { BookId = id });
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DeleteBookAsync => Exception occurred");
            return ExecuteResult(Result<BookModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpPost("{id}/edition")]
    [Permission("Book.Create")]
    public async Task<IActionResult> CreateBookEditionAsync(int id, [FromForm] BookEditionCreateRequestModel requestModel, IFormFile? photo)
    {
        try
        {
            _logger.LogInformation("Create Book Edition Async => Creating edition for BookId {BookId}", id);
            requestModel.BookId = id;
            
            if (photo != null && photo.Length > 0)
            {
                var url = await _fileStorageService.UploadImageAsync(photo);
                if (url != null)
                {
                    requestModel.CoverImageUrl = url;
                }
            }

            var response = await _bookService.CreateBookEditionAsync(requestModel);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "CreateBookEditionAsync => Exception occurred");
            return ExecuteResult(Result<BookEditionModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpPatch("{id}/edition/{editionId}")]
    [Permission("Book.Update")]
    public async Task<IActionResult> UpdateBookEditionAsync(int id, int editionId, [FromForm] BookEditionPatchRequestModel requestModel, IFormFile? photo)
    {
        try
        {
            _logger.LogInformation("Update Book Edition Async => Updating edition {EditionId} for BookId {BookId}", editionId, id);
            requestModel.BookId = id;
            requestModel.BookEditionId = editionId;
            
            if (photo != null && photo.Length > 0)
            {
                var url = await _fileStorageService.UploadImageAsync(photo);
                if (url != null)
                {
                    requestModel.CoverImageUrl = url;
                }
            }

            var response = await _bookService.UpdateBookEditionAsync(requestModel);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "UpdateBookEditionAsync => Exception occurred");
            return ExecuteResult(Result<BookEditionModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }

    [HttpDelete("{id}/edition/{editionId}")]
    [Permission("Book.Delete")]
    public async Task<IActionResult> DeleteBookEditionAsync(int id, int editionId)
    {
        try
        {
            _logger.LogInformation("Delete Book Edition Async => Deleting edition {EditionId} for BookId {BookId}", editionId, id);
            
            var requestModel = new BookEditionDeleteRequestModel { BookEditionId = editionId };
            var response = await _bookService.DeleteBookEditionAsync(requestModel);
            return ExecuteResult(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "DeleteBookEditionAsync => Exception occurred");
            return ExecuteResult(Result<BookEditionModel>.SystemError("Internal Server Error: " + ex.Message));
        }
    }
}
