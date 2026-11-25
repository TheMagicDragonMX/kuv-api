namespace kuv_api.Models.Requests;

/// <summary>
/// Data sent when recording a cube-chat notification or mention.
/// </summary>
public class CubeChatNotificationRequest
{
	/// <summary>
	/// Message text received or sent in cube-chat.
	/// </summary>
	public required string Message { get; set; }

	/// <summary>
	/// Optional cube identifier associated with the chat.
	/// </summary>
	public string? CubeId { get; set; }
}

/// <summary>
/// Data sent by a super admin when updating a moderation report status.
/// </summary>
public class UpdateReportStatusRequest
{
	/// <summary>
	/// New status (<c>reviewed</c>, <c>resolved</c>, or <c>dismissed</c>).
	/// </summary>
	public required string Status { get; set; }

	/// <summary>
	/// Optional resolution note sent to the reporting user.
	/// </summary>
	public string? Note { get; set; }
}

/// <summary>
/// Data sent by a super admin when moderating a creation or comment.
/// </summary>
public class ModerateContentRequest
{
	/// <summary>
	/// Action to perform (<c>hide</c> or <c>delete</c>).
	/// </summary>
	public required string Action { get; set; }

	/// <summary>
	/// Reason explaining why the content was moderated.
	/// </summary>
	public required string Reason { get; set; }
}
