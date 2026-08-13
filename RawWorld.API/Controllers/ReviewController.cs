namespace RawWorld.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RawWorld.API.DTOs;
using RawWorld.API.Services;

[ApiController, Route("api/products/{productId:int}/reviews"), Authorize]
public class ReviewController(IReviewService svc) : ApiControllerBase
{
    // The API denies anonymous callers by default (see the fallback policy in
    // Program.cs), so the public read has to opt out explicitly.
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Get(int productId,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        Ok(await svc.GetForProductAsync(productId, page, pageSize));

    [HttpPost]
    public async Task<IActionResult> Create(int productId, CreateReviewDto dto) =>
        Result(await svc.AddAsync(UserId, productId, dto), Ok());

    [HttpPut("{reviewId:int}")]
    public async Task<IActionResult> Update(int productId, int reviewId, CreateReviewDto dto) =>
        Result(await svc.UpdateAsync(UserId, productId, reviewId, dto), NoContent());

    [HttpDelete("{reviewId:int}")]
    public async Task<IActionResult> Delete(int productId, int reviewId) =>
        Result(await svc.DeleteAsync(UserId, productId, reviewId, IsAdmin), NoContent());

    [HttpPost("{reviewId:int}/helpful")]
    public async Task<IActionResult> MarkHelpful(int productId, int reviewId) =>
        Result(await svc.MarkHelpfulAsync(UserId, productId, reviewId), NoContent());

    private IActionResult Result(ReviewWriteResult result, IActionResult ok) => result switch
    {
        ReviewWriteResult.Ok => ok,
        ReviewWriteResult.InvalidRating => BadRequest("Rating must be between 1 and 5."),
        ReviewWriteResult.ProductUnavailable => NotFound("That product is no longer available."),
        ReviewWriteResult.AlreadyReviewed => Conflict("You have already reviewed this product."),
        ReviewWriteResult.OwnReview => BadRequest("You cannot mark your own review as helpful."),
        _ => NotFound()
    };
}
