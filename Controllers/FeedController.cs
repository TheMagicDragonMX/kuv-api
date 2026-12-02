using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using kuv_api.Models.Exceptions;
using kuv_api.Models.Responses;
using kuv_api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace kuv_api.Controllers;

/// <summary>
/// The categories of the feed, the home page of the web app. Each category has its own endpoint.
/// </summary>
[ApiController]
[Authorize]
[Route("feed")]
public class FeedController(FeedService feedService) : ControllerBase
{
    private readonly FeedService feedService = feedService;

    /// <summary>
    /// The newest public creations, the most recent first.
    /// </summary>
    /// <param name="limit">
    /// How many to answer at most (default <see cref="FeedService.DefaultLimit"/>, never more than <see cref="FeedService.MaxLimit"/>).
    /// </param>
    /// <returns>
    /// 200 OK with the creations.
    /// </returns>
    [HttpGet("new")]
    public async Task<ActionResult<List<FeedCreationResponse>>> New([FromQuery] int limit = FeedService.DefaultLimit)
    {
        return Ok(await feedService.NewCreations(ViewerId(), limit));
    }

    /// <summary>
    /// The top creation, which the home page shows above the categories, bigger than the rest. For now it is the
    /// newest public creation.
    /// </summary>
    /// <returns>
    /// 200 OK with the creation, or 204 No Content when there is no public creation yet.
    /// </returns>
    [HttpGet("top")]
    public async Task<ActionResult<FeedCreationResponse>> Top()
    {
        var creation = await feedService.TopCreation(ViewerId());

        if (creation is null)
        {
            return NoContent();
        }

        return Ok(creation);
    }

    private int ViewerId()
    {
        var subject = User.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!int.TryParse(subject, out var userId))
        {
            throw new UnauthorizedException("The token has no valid user.");
        }

        return userId;
    }
}
