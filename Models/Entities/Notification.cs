using kuv_api.Models.Entities.Base;

namespace kuv_api.Models.Entities;

/// <summary>
/// A notification delivered to a user about social activity, popularity milestones,
/// trending creations, moderation events, or cube-chat messages.
/// </summary>
public class Notification : BaseEntity, ICreatedAt
{
	/// <summary>
	/// Identifier of the user who receives this notification.
	/// </summary>
	public required int UserId { get; set; }

	/// <summary>
	/// Navigation property to the recipient user.
	/// </summary>
	public User User { get; set; } = null!;

	/// <summary>
	/// Optional identifier of the user who triggered the event (null for system milestones).
	/// </summary>
	public int? ActorId { get; set; }

	/// <summary>
	/// Navigation property to the actor user, when applicable.
	/// </summary>
	public User? Actor { get; set; }

	/// <summary>
	/// Notification category code (e.g. <c>comment</c>, <c>comment_reply</c>, <c>mention</c>,
	/// <c>comment_like</c>, <c>follow</c>, <c>followed_creation</c>, <c>popularity_milestone</c>,
	/// <c>trending_creation</c>, <c>report_status</c>, <c>moderation_notice</c>, <c>cube_chat</c>).
	/// </summary>
	public required string Type { get; set; }

	/// <summary>
	/// Short heading shown in the notifications panel.
	/// </summary>
	public required string Title { get; set; }

	/// <summary>
	/// Descriptive message explaining what happened.
	/// </summary>
	public required string Message { get; set; }

	/// <summary>
	/// Optional target entity kind (<c>creation</c>, <c>user</c>, <c>comment</c>, <c>report</c>, or <c>cube_chat</c>).
	/// </summary>
	public string? TargetType { get; set; }

	/// <summary>
	/// Optional identifier of the related entity.
	/// </summary>
	public int? TargetId { get; set; }

	/// <summary>
	/// Optional client route to open when the notification is clicked.
	/// </summary>
	public string? Link { get; set; }

	/// <summary>
	/// Whether the recipient has marked this notification as read.
	/// </summary>
	public bool IsRead { get; set; } = false;

	/// <summary>
	/// When the notification was created.
	/// </summary>
	public DateTime CreatedAt { get; set; }
}
