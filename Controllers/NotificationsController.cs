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
/// Endpoints for reading, marking as read, and managing user notifications.
/// </summary>
[ApiController]
[Authorize]
[Route("notifications")]
public class NotificationsController(NotificationService notificationService) : ControllerBase
{
	private readonly NotificationService notificationService = notificationService;

	/// <summary>
	/// Returns the unread count and latest notifications for the signed-in user.
	/// </summary>
	/// <param name="unreadOnly">
	/// Optional filter to return only unread notifications.
	/// </param>
	/// <param name="limit">
	/// Maximum number of notifications to return.
	/// </param>
	/// <returns>
	/// 200 OK with unread count and notification items.
	/// </returns>
	[HttpGet]
	public async Task<ActionResult<NotificationsSummaryResponse>> List(
		[FromQuery] bool unreadOnly = false,
		[FromQuery] int limit = NotificationService.DefaultLimit
	) => Ok(await notificationService.GetNotifications(ViewerId(), unreadOnly, limit));

	/// <summary>
	/// Returns only the unread notification count for the signed-in user.
	/// </summary>
	/// <returns>
	/// 200 OK with the unread count.
	/// </returns>
	[HttpGet("unread-count")]
	public async Task<ActionResult<UnreadCountResponse>> UnreadCount() =>
		Ok(await notificationService.GetUnreadCount(ViewerId()));

	/// <summary>
	/// Marks a single notification as read.
	/// </summary>
	/// <param name="id">
	/// Identifier of the notification.
	/// </param>
	/// <returns>
	/// 204 No Content.
	/// </returns>
	[HttpPost("{id:int}/read")]
	public async Task<IActionResult> MarkAsRead(int id)
	{
		await notificationService.MarkAsRead(ViewerId(), id);
		return NoContent();
	}

	/// <summary>
	/// Marks all unread notifications of the signed-in user as read.
	/// </summary>
	/// <returns>
	/// 204 No Content.
	/// </returns>
	[HttpPost("read-all")]
	public async Task<IActionResult> MarkAllAsRead()
	{
		await notificationService.MarkAllAsRead(ViewerId());
		return NoContent();
	}

	/// <summary>
	/// Deletes a notification belonging to the signed-in user.
	/// </summary>
	/// <param name="id">
	/// Identifier of the notification.
	/// </param>
	/// <returns>
	/// 204 No Content.
	/// </returns>
	[HttpDelete("{id:int}")]
	public async Task<IActionResult> Delete(int id)
	{
		await notificationService.Delete(ViewerId(), id);
		return NoContent();
	}

	/// <summary>
	/// Records a cube-chat notification or <c>@username</c> mention from cube-chat.
	/// </summary>
	/// <param name="request">
	/// Message text and optional cube id.
	/// </param>
	/// <returns>
	/// 204 No Content.
	/// </returns>
	[HttpPost("cube-chat")]
	public async Task<IActionResult> RecordCubeChat(CubeChatNotificationRequest request)
	{
		await notificationService.RecordCubeChat(ViewerId(), request);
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
