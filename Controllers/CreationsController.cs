using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using kuv_api.Models.Exceptions;
using kuv_api.Models.Requests;
using kuv_api.Models.Responses;
using kuv_api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace kuv_api.Controllers;

/// <summary>
/// Endpoints for managing user creations and their videos.
/// </summary>
[ApiController]
[Authorize]
[Route("creations")]
public class CreationsController(CreationService creationService) : ControllerBase
{
	private readonly CreationService creationService = creationService;

	/// <summary>
	/// Returns all creations of the current authenticated user.
	/// </summary>
	[HttpGet("me")]
	public async Task<ActionResult<List<CreationResponse>>> GetMyCreations()
	{
		return Ok(await creationService.GetUserCreations(ViewerId(), ViewerId()));
	}

	/// <summary>
	/// Returns creations of a specific user.
	/// If viewing another user, returns only their public creations.
	/// </summary>
	[HttpGet("user/{userId:int}")]
	public async Task<ActionResult<List<CreationResponse>>> GetUserCreations(int userId)
	{
		return Ok(await creationService.GetUserCreations(ViewerId(), userId));
	}

	/// <summary>
	/// Returns a specific creation by ID, with its program file.
	/// </summary>
	[HttpGet("{id:int}")]
	public async Task<ActionResult<CreationDetailResponse>> GetCreation(int id)
	{
		return Ok(await creationService.GetCreation(ViewerId(), id));
	}

	/// <summary>
	/// What describes a creation, without its program: its title, its description, its author (with their picture)
	/// and its likes, like a creation of the feed.
	/// </summary>
	/// <param name="id">
	/// Identifier of the creation.
	/// </param>
	/// <returns>
	/// 200 OK with the creation.
	/// </returns>
	[HttpGet("{id:int}/info")]
	public async Task<ActionResult<FeedCreationResponse>> GetCreationInfo(int id)
	{
		return Ok(await creationService.GetCreationInfo(ViewerId(), id));
	}

	/// <summary>
	/// The program file of a creation alone: its <c>version</c>, the <c>program</c> and the <c>environment</c>.
	/// </summary>
	/// <param name="id">
	/// Identifier of the creation.
	/// </param>
	/// <returns>
	/// 200 OK with the program file.
	/// </returns>
	[HttpGet("{id:int}/program")]
	public async Task<IActionResult> GetProgram(int id)
	{
		return Ok(await creationService.GetProgramFile(ViewerId(), id));
	}

	/// <summary>
	/// Adds a like from the signed-in user to a creation. Liking it again changes nothing.
	/// </summary>
	/// <param name="id">
	/// Identifier of the creation.
	/// </param>
	/// <returns>
	/// 204 No Content.
	/// </returns>
	[HttpPut("{id:int}/like")]
	public async Task<IActionResult> Like(int id)
	{
		await creationService.LikeCreation(ViewerId(), id);
		return NoContent();
	}

	/// <summary>
	/// Takes back the like of the signed-in user on a creation. Taking back a like that was not given changes nothing.
	/// </summary>
	/// <param name="id">
	/// Identifier of the creation.
	/// </param>
	/// <returns>
	/// 204 No Content.
	/// </returns>
	[HttpDelete("{id:int}/like")]
	public async Task<IActionResult> Unlike(int id)
	{
		await creationService.UnlikeCreation(ViewerId(), id);
		return NoContent();
	}

	/// <summary>
	/// Streams or serves the video file for a creation, the one recorded for a theme (<c>dark</c>, the default, or
	/// <c>light</c>).
	/// </summary>
	[HttpGet("{id:int}/video")]
	public async Task<IActionResult> GetVideo(int id, [FromQuery] string theme = "dark")
	{
		var (video, contentType) = await creationService.GetCreationVideo(ViewerId(), id, theme);
		return File(video.Content, contentType, video.LastModified, entityTag: null, enableRangeProcessing: true);
	}

	/// <summary>
	/// Serves the thumbnail of a creation: a 64x64 PNG of the face of the cube with the most LEDs on during its
	/// video, recorded with it.
	/// </summary>
	[HttpGet("{id:int}/thumbnail")]
	public async Task<IActionResult> GetThumbnail(int id)
	{
		var thumbnail = await creationService.GetCreationThumbnail(ViewerId(), id);
		return File(thumbnail.Content, "image/png");
	}

	/// <summary>
	/// Creates a new creation for the current user.
	/// </summary>
	[HttpPost]
	[Consumes("multipart/form-data")]
	[RequestSizeLimit(100 * 1024 * 1024)]
	public async Task<ActionResult<CreationDetailResponse>> Create([FromForm] CreateCreationRequest request)
	{
		var response = await creationService.Create(ViewerId(), request);
		return CreatedAtAction(nameof(GetCreation), new { id = response.Id }, response);
	}

	/// <summary>
	/// Updates an existing creation.
	/// </summary>
	[HttpPut("{id:int}")]
	[Consumes("multipart/form-data")]
	[RequestSizeLimit(100 * 1024 * 1024)]
	public async Task<ActionResult<CreationDetailResponse>> Update(int id, [FromForm] UpdateCreationRequest request)
	{
		return Ok(await creationService.Update(ViewerId(), id, request));
	}

	/// <summary>
	/// Toggles or sets the public visibility of a creation.
	/// </summary>
	[HttpPatch("{id:int}/visibility")]
	public async Task<ActionResult<CreationResponse>> SetVisibility(int id, [FromBody] SetVisibilityRequest request)
	{
		return Ok(await creationService.SetVisibility(ViewerId(), id, request.IsPublic));
	}

	/// <summary>
	/// Deletes a creation and its folder, with its program file and its video.
	/// </summary>
	[HttpDelete("{id:int}")]
	public async Task<IActionResult> Delete(int id)
	{
		await creationService.Delete(ViewerId(), id);
		return NoContent();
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
