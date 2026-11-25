namespace kuv_api.Models.Responses;

/// <summary>
/// A single notification item returned to the signed-in user.
/// </summary>
/// <param name="Id">
/// Identifier of the notification.
/// </param>
/// <param name="Type">
/// Category code of the notification.
/// </param>
/// <param name="Title">
/// Short heading.
/// </param>
/// <param name="Message">
/// Full notification message.
/// </param>
/// <param name="ActorId">
/// Optional identifier of the user who triggered the notification.
/// </param>
/// <param name="ActorUsername">
/// Optional username of the actor.
/// </param>
/// <param name="ActorPhoto">
/// Optional profile photo URL of the actor.
/// </param>
/// <param name="TargetType">
/// Optional target entity type.
/// </param>
/// <param name="TargetId">
/// Optional target entity identifier.
/// </param>
/// <param name="Link">
/// Optional frontend route to navigate to.
/// </param>
/// <param name="IsRead">
/// Whether the notification has been read.
/// </param>
/// <param name="CreatedAt">
/// When the notification was created.
/// </param>
public sealed record NotificationResponse(
	int Id,
	string Type,
	string Title,
	string Message,
	int? ActorId,
	string? ActorUsername,
	string? ActorPhoto,
	string? TargetType,
	int? TargetId,
	string? Link,
	bool IsRead,
	DateTime CreatedAt
);

/// <summary>
/// Unread counter and recent notifications for the signed-in user.
/// </summary>
/// <param name="UnreadCount">
/// Total number of unread notifications.
/// </param>
/// <param name="Items">
/// Notification items ordered newest first.
/// </param>
public sealed record NotificationsSummaryResponse(
	int UnreadCount,
	List<NotificationResponse> Items
);

/// <summary>
/// Unread notification count response.
/// </summary>
/// <param name="UnreadCount">
/// Total number of unread notifications.
/// </param>
public sealed record UnreadCountResponse(int UnreadCount);
