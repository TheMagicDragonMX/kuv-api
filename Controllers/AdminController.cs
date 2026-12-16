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
/// The super admin panel. Every endpoint needs the access token of a super admin; anyone else gets 403.
/// </summary>
[ApiController]
[Authorize]
[Route("admin")]
public class AdminController(AdminService adminService) : ControllerBase
{
	private readonly AdminService adminService = adminService;

	/// <summary>
	/// Every creation of every user, public or private, the most recent first, with its author.
	/// </summary>
	/// <exception cref="ForbiddenException">
	/// The viewer is not a super admin.
	/// </exception>
	[HttpGet("creations")]
	public async Task<ActionResult<List<AdminCreationResponse>>> GetAllCreations()
	{
		return Ok(await adminService.GetAllCreations(ViewerId()));
	}

	/// <summary>
	/// Replaces the preview of any creation: <c>videoDark</c> and <c>videoLight</c>, both required.
	/// Nothing else of the creation changes.
	/// </summary>
	/// <exception cref="ForbiddenException">
	/// The viewer is not a super admin.
	/// </exception>
	/// <exception cref="NotFoundException">
	/// The creation does not exist.
	/// </exception>
	/// <exception cref="BadRequestException">
	/// A video is missing.
	/// </exception>
	[HttpPut("creations/{id:int}/preview")]
	[Consumes("multipart/form-data")]
	[RequestSizeLimit(100 * 1024 * 1024)]
	public async Task<ActionResult<CreationResponse>> SetPreview(int id, [FromForm] SetPreviewRequest request)
	{
		return Ok(await adminService.SetPreview(ViewerId(), id, request));
	}

	/// <summary>
	/// The common objects of the library, in their order.
	/// </summary>
	/// <exception cref="ForbiddenException">
	/// The viewer is not a super admin.
	/// </exception>
	[HttpGet("objects")]
	public async Task<ActionResult<List<LibraryObjectResponse>>> GetCommonObjects()
	{
		return Ok(await adminService.GetCommonObjects(ViewerId()));
	}

	/// <summary>
	/// Adds a common object: its <c>name</c> and its <c>drawing</c>.
	/// </summary>
	/// <exception cref="ForbiddenException">
	/// The viewer is not a super admin.
	/// </exception>
	/// <exception cref="BadRequestException">
	/// The name is empty or too long, or the drawing is not valid.
	/// </exception>
	[HttpPost("objects")]
	public async Task<ActionResult<LibraryObjectResponse>> CreateCommonObject(CommonObjectRequest request)
	{
		return Ok(await adminService.CreateCommonObject(ViewerId(), request));
	}

	/// <summary>
	/// Changes the name and drawing of a common object.
	/// </summary>
	/// <exception cref="ForbiddenException">
	/// The viewer is not a super admin.
	/// </exception>
	/// <exception cref="NotFoundException">
	/// There is no common object with that id.
	/// </exception>
	/// <exception cref="BadRequestException">
	/// The name is empty or too long, or the drawing is not valid.
	/// </exception>
	[HttpPut("objects/{id:int}")]
	public async Task<ActionResult<LibraryObjectResponse>> UpdateCommonObject(int id, CommonObjectRequest request)
	{
		return Ok(await adminService.UpdateCommonObject(ViewerId(), id, request));
	}

	/// <summary>
	/// Deletes a common object. Creations that copied it keep their copy.
	/// </summary>
	/// <exception cref="ForbiddenException">
	/// The viewer is not a super admin.
	/// </exception>
	/// <exception cref="NotFoundException">
	/// There is no common object with that id.
	/// </exception>
	[HttpDelete("objects/{id:int}")]
	public async Task<IActionResult> DeleteCommonObject(int id)
	{
		await adminService.DeleteCommonObject(ViewerId(), id);
		return NoContent();
	}

	/// <summary>
	/// The common backgrounds of the library, in their order.
	/// </summary>
	/// <exception cref="ForbiddenException">
	/// The viewer is not a super admin.
	/// </exception>
	[HttpGet("backgrounds")]
	public async Task<ActionResult<List<LibraryBackgroundResponse>>> GetCommonBackgrounds()
	{
		return Ok(await adminService.GetCommonBackgrounds(ViewerId()));
	}

	/// <summary>
	/// Adds a common background: its <c>name</c> and its <c>drawing</c>.
	/// </summary>
	/// <exception cref="ForbiddenException">
	/// The viewer is not a super admin.
	/// </exception>
	/// <exception cref="BadRequestException">
	/// The name is empty or too long, or the drawing is not valid.
	/// </exception>
	[HttpPost("backgrounds")]
	public async Task<ActionResult<LibraryBackgroundResponse>> CreateCommonBackground(CommonBackgroundRequest request)
	{
		return Ok(await adminService.CreateCommonBackground(ViewerId(), request));
	}

	/// <summary>
	/// Changes the name and drawing of a common background.
	/// </summary>
	/// <exception cref="ForbiddenException">
	/// The viewer is not a super admin.
	/// </exception>
	/// <exception cref="NotFoundException">
	/// There is no common background with that id.
	/// </exception>
	/// <exception cref="BadRequestException">
	/// The name is empty or too long, or the drawing is not valid.
	/// </exception>
	[HttpPut("backgrounds/{id:int}")]
	public async Task<ActionResult<LibraryBackgroundResponse>> UpdateCommonBackground(int id, CommonBackgroundRequest request)
	{
		return Ok(await adminService.UpdateCommonBackground(ViewerId(), id, request));
	}

	/// <summary>
	/// Deletes a common background. Creations that copied it keep their copy.
	/// </summary>
	/// <exception cref="ForbiddenException">
	/// The viewer is not a super admin.
	/// </exception>
	/// <exception cref="NotFoundException">
	/// There is no common background with that id.
	/// </exception>
	[HttpDelete("backgrounds/{id:int}")]
	public async Task<IActionResult> DeleteCommonBackground(int id)
	{
		await adminService.DeleteCommonBackground(ViewerId(), id);
		return NoContent();
	}

	/// <summary>
	/// Lists moderation reports, optionally filtered by status.
	/// </summary>
	[HttpGet("reports")]
	public async Task<ActionResult<List<ReportResponse>>> GetReports([FromQuery] string? status = null) =>
		Ok(await adminService.GetReports(ViewerId(), status));

	/// <summary>
	/// Updates the status of a moderation report and notifies the reporting user.
	/// </summary>
	[HttpPut("reports/{id:int}/status")]
	public async Task<ActionResult<ReportResponse>> UpdateReportStatus(int id, UpdateReportStatusRequest request) =>
		Ok(await adminService.UpdateReportStatus(ViewerId(), id, request));

	/// <summary>
	/// Moderates a creation (hide or delete) and notifies its owner with the reason.
	/// </summary>
	[HttpPost("creations/{id:int}/moderate")]
	public async Task<IActionResult> ModerateCreation(int id, ModerateContentRequest request)
	{
		await adminService.ModerateCreation(ViewerId(), id, request);
		return NoContent();
	}

	/// <summary>
	/// Deletes a comment for moderation and notifies its author with the reason.
	/// </summary>
	[HttpPost("comments/{id:int}/moderate")]
	public async Task<IActionResult> ModerateComment(int id, ModerateContentRequest request)
	{
		await adminService.ModerateComment(ViewerId(), id, request);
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
