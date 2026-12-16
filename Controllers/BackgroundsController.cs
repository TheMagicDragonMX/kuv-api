using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using kuv_api.Models.Exceptions;
using kuv_api.Models.Responses;
using kuv_api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace kuv_api.Controllers;

/// <summary>
/// The library of backgrounds: the backgrounds of the creations of the signed-in user, and the common ones.
/// </summary>
[ApiController]
[Authorize]
[Route("backgrounds")]
public class BackgroundsController(BackgroundLibraryService backgroundLibraryService) : ControllerBase
{
	private readonly BackgroundLibraryService backgroundLibraryService = backgroundLibraryService;

	/// <summary>
	/// The backgrounds of every creation of the signed-in user, grouped by creation: the creation changed last first.
	/// </summary>
	[HttpGet("mine")]
	public async Task<ActionResult<List<CreationBackgroundsResponse>>> GetMine()
	{
		return Ok(await backgroundLibraryService.GetUserBackgrounds(ViewerId()));
	}

	/// <summary>
	/// The common backgrounds, offered to everyone, also without signing in.
	/// </summary>
	[AllowAnonymous]
	[HttpGet("common")]
	public async Task<ActionResult<List<LibraryBackgroundResponse>>> GetCommon()
	{
		return Ok(await backgroundLibraryService.GetCommonBackgrounds());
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
