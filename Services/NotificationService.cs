using System.Text.RegularExpressions;
using kuv_api.Data;
using kuv_api.Models.Entities;
using kuv_api.Models.Exceptions;
using kuv_api.Models.Requests;
using kuv_api.Models.Responses;
using Microsoft.EntityFrameworkCore;

namespace kuv_api.Services;

/// <summary>
/// Creates, queries, and manages user notifications across social interactions,
/// milestones, trending creations, moderation notices, and cube-chat activity.
/// </summary>
public sealed partial class NotificationService(KuvDbContext dbContext, ProfilePhotoService photos)
{
	/// <summary>
	/// Default number of notifications returned when no limit is specified.
	/// </summary>
	public const int DefaultLimit = 50;

	/// <summary>
	/// Maximum number of notifications returned in a single query.
	/// </summary>
	public const int MaxLimit = 100;

	private static readonly int[] LikeMilestones = [ 5, 10, 25, 50, 100 ];

	private readonly KuvDbContext dbContext = dbContext;

	private readonly ProfilePhotoService photos = photos;

	/// <summary>
	/// Returns the unread count and latest notifications for the signed-in user.
	/// </summary>
	/// <param name="userId">
	/// Identifier of the signed-in user.
	/// </param>
	/// <param name="unreadOnly">
	/// When true, only unread notifications are returned in the list.
	/// </param>
	/// <param name="limit">
	/// Maximum number of items to return.
	/// </param>
	/// <returns>
	/// Unread count and ordered notification items.
	/// </returns>
	public async Task<NotificationsSummaryResponse> GetNotifications(int userId, bool unreadOnly = false, int limit = DefaultLimit)
	{
		var clampedLimit = Math.Clamp(limit, 1, MaxLimit);

		var unreadCount = await dbContext.Notifications.CountAsync(notification =>
			notification.UserId == userId &&
			!notification.IsRead
		);

		var query = dbContext.Notifications.Where(notification => notification.UserId == userId);

		if (unreadOnly)
		{
			query = query.Where(notification => !notification.IsRead);
		}

		var raw = await query
			.OrderByDescending(notification => notification.CreatedAt)
			.ThenByDescending(notification => notification.Id)
			.Take(clampedLimit)
			.Select(notification => new
			{
				notification.Id,
				notification.Type,
				notification.Title,
				notification.Message,
				notification.ActorId,
				ActorUsername = notification.Actor != null ? notification.Actor.Username : null,
				notification.TargetType,
				notification.TargetId,
				notification.Link,
				notification.IsRead,
				notification.CreatedAt
			})
			.ToListAsync();

		var actorIds = raw
			.Where(item => item.ActorId.HasValue)
			.Select(item => item.ActorId!.Value)
			.Distinct()
			.ToList();

		var photoUrls = new Dictionary<int, string?>();

		foreach (var actorId in actorIds)
		{
			photoUrls[actorId] = await photos.UrlFor(actorId);
		}

		var items = raw
			.Select(item => new NotificationResponse(
				Id: item.Id,
				Type: item.Type,
				Title: item.Title,
				Message: item.Message,
				ActorId: item.ActorId,
				ActorUsername: item.ActorUsername,
				ActorPhoto: item.ActorId.HasValue ? photoUrls[item.ActorId.Value] : null,
				TargetType: item.TargetType,
				TargetId: item.TargetId,
				Link: item.Link,
				IsRead: item.IsRead,
				CreatedAt: item.CreatedAt
			))
			.ToList();

		return new NotificationsSummaryResponse(unreadCount, items);
	}

	/// <summary>
	/// Returns only the unread notification count for the signed-in user.
	/// </summary>
	/// <param name="userId">
	/// Identifier of the signed-in user.
	/// </param>
	/// <returns>
	/// Unread count wrapper.
	/// </returns>
	public async Task<UnreadCountResponse> GetUnreadCount(int userId)
	{
		var count = await dbContext.Notifications.CountAsync(notification =>
			notification.UserId == userId &&
			!notification.IsRead
		);

		return new UnreadCountResponse(count);
	}

	/// <summary>
	/// Marks a single notification as read for its owner.
	/// </summary>
	/// <param name="userId">
	/// Identifier of the signed-in user.
	/// </param>
	/// <param name="notificationId">
	/// Identifier of the notification.
	/// </param>
	/// <exception cref="NotFoundException">
	/// The notification does not exist.
	/// </exception>
	/// <exception cref="ForbiddenException">
	/// The notification belongs to another user.
	/// </exception>
	public async Task MarkAsRead(int userId, int notificationId)
	{
		var notification = await dbContext.Notifications.FirstOrDefaultAsync(item => item.Id == notificationId)
			?? throw new NotFoundException("La notificación no existe.");

		if (notification.UserId != userId)
		{
			throw new ForbiddenException("No tienes permiso para modificar esta notificación.");
		}

		if (!notification.IsRead)
		{
			notification.IsRead = true;
			await dbContext.SaveChangesAsync();
		}
	}

	/// <summary>
	/// Marks all unread notifications of the signed-in user as read.
	/// </summary>
	/// <param name="userId">
	/// Identifier of the signed-in user.
	/// </param>
	public async Task MarkAllAsRead(int userId)
	{
		await dbContext.Notifications
			.Where(notification =>
				notification.UserId == userId &&
				!notification.IsRead
			)
			.ExecuteUpdateAsync(setters => setters.SetProperty(notification => notification.IsRead, true));
	}

	/// <summary>
	/// Deletes a notification belonging to the signed-in user.
	/// </summary>
	/// <param name="userId">
	/// Identifier of the signed-in user.
	/// </param>
	/// <param name="notificationId">
	/// Identifier of the notification.
	/// </param>
	/// <exception cref="NotFoundException">
	/// The notification does not exist.
	/// </exception>
	/// <exception cref="ForbiddenException">
	/// The notification belongs to another user.
	/// </exception>
	public async Task Delete(int userId, int notificationId)
	{
		var notification = await dbContext.Notifications.FirstOrDefaultAsync(item => item.Id == notificationId)
			?? throw new NotFoundException("La notificación no existe.");

		if (notification.UserId != userId)
		{
			throw new ForbiddenException("No tienes permiso para eliminar esta notificación.");
		}

		dbContext.Notifications.Remove(notification);
		await dbContext.SaveChangesAsync();
	}

	/// <summary>
	/// Records a cube-chat notification for the signed-in user and notifies any mentioned users.
	/// </summary>
	/// <param name="userId">
	/// Identifier of the signed-in user in cube-chat.
	/// </param>
	/// <param name="request">
	/// Cube-chat message text and optional cube id.
	/// </param>
	/// <exception cref="BadRequestException">
	/// The message is empty.
	/// </exception>
	public async Task RecordCubeChat(int userId, CubeChatNotificationRequest request)
	{
		var text = request.Message?.Trim() ?? string.Empty;

		if (string.IsNullOrWhiteSpace(text))
		{
			throw new BadRequestException("El mensaje no puede estar vacío.");
		}

		var senderUsername = await dbContext.Users
			.Where(user => user.Id == userId)
			.Select(user => user.Username)
			.FirstOrDefaultAsync()
			?? "Un usuario";

		var preview = text.Length > 120 ? $"{text[..117]}..." : text;
		var cubeLabel = string.IsNullOrWhiteSpace(request.CubeId) ? "Cube Chat" : $"Cube Chat ({request.CubeId.Trim()})";

		var mentionedUserIds = await ResolveMentionedUserIds(text, excludeUserId: userId);

		if (mentionedUserIds.Count > 0)
		{
			foreach (var mentionedId in mentionedUserIds)
			{
				dbContext.Notifications.Add(new Notification
				{
					UserId = mentionedId,
					ActorId = userId,
					Type = "cube_chat",
					Title = $"Mención en {cubeLabel}",
					Message = $"@{senderUsername} te mencionó en cube-chat: \"{preview}\"",
					TargetType = "cube_chat",
					Link = "/cube-chat"
				});
			}
		}
		else
		{
			dbContext.Notifications.Add(new Notification
			{
				UserId = userId,
				ActorId = null,
				Type = "cube_chat",
				Title = $"Mensaje en {cubeLabel}",
				Message = preview,
				TargetType = "cube_chat",
				Link = "/cube-chat"
			});
		}

		await dbContext.SaveChangesAsync();
	}

	/// <summary>
	/// Notifies the creation owner, parent comment author (for replies), and any <c>@username</c> mentions.
	/// </summary>
	public async Task NotifyCommentAndMentions(
		int actorId,
		string actorUsername,
		int creationId,
		string creationTitle,
		int creationOwnerId,
		int commentId,
		string content,
		int? parentCommentAuthorId
	)
	{
		var notifiedUsers = new HashSet<int> { actorId };
		var preview = content.Length > 100 ? $"{content[..97]}..." : content;
		var link = $"/animation/{creationId}";

		if (parentCommentAuthorId is int replyTargetId && notifiedUsers.Add(replyTargetId))
		{
			dbContext.Notifications.Add(new Notification
			{
				UserId = replyTargetId,
				ActorId = actorId,
				Type = "comment_reply",
				Title = "Respuesta a tu comentario",
				Message = $"@{actorUsername} respondió a tu comentario en \"{creationTitle}\": \"{preview}\"",
				TargetType = "comment",
				TargetId = commentId,
				Link = link
			});
		}

		if (notifiedUsers.Add(creationOwnerId))
		{
			dbContext.Notifications.Add(new Notification
			{
				UserId = creationOwnerId,
				ActorId = actorId,
				Type = "comment",
				Title = "Nuevo comentario en tu animación",
				Message = $"@{actorUsername} comentó en \"{creationTitle}\": \"{preview}\"",
				TargetType = "creation",
				TargetId = creationId,
				Link = link
			});
		}

		var mentionedUserIds = await ResolveMentionedUserIds(content, excludeUserId: actorId);

		foreach (var mentionedId in mentionedUserIds)
		{
			if (!notifiedUsers.Add(mentionedId))
			{
				continue;
			}

			dbContext.Notifications.Add(new Notification
			{
				UserId = mentionedId,
				ActorId = actorId,
				Type = "mention",
				Title = "Te mencionaron en un comentario",
				Message = $"@{actorUsername} te mencionó en \"{creationTitle}\": \"{preview}\"",
				TargetType = "comment",
				TargetId = commentId,
				Link = link
			});
		}

		await dbContext.SaveChangesAsync();
	}

	/// <summary>
	/// Notifies a comment author of a new like and checks popularity milestones.
	/// </summary>
	public async Task NotifyCommentLike(int actorId, int commentId, int commentAuthorId, int creationId, string creationTitle)
	{
		var actorUsername = await dbContext.Users
			.Where(user => user.Id == actorId)
			.Select(user => user.Username)
			.FirstOrDefaultAsync()
			?? "Alguien";

		var link = $"/animation/{creationId}";

		if (actorId != commentAuthorId)
		{
			var alreadyNotifiedLike = await dbContext.Notifications.AnyAsync(notification =>
				notification.UserId == commentAuthorId &&
				notification.ActorId == actorId &&
				notification.Type == "comment_like" &&
				notification.TargetType == "comment" &&
				notification.TargetId == commentId &&
				!notification.IsRead
			);

			if (!alreadyNotifiedLike)
			{
				dbContext.Notifications.Add(new Notification
				{
					UserId = commentAuthorId,
					ActorId = actorId,
					Type = "comment_like",
					Title = "Le gustó tu comentario",
					Message = $"A @{actorUsername} le gustó tu comentario en \"{creationTitle}\".",
					TargetType = "comment",
					TargetId = commentId,
					Link = link
				});
			}
		}

		var totalLikes = await dbContext.CommentLikes.CountAsync(like => like.CommentId == commentId);

		if (LikeMilestones.Contains(totalLikes))
		{
			var milestoneTitle = "Hito de popularidad";
			var milestoneMessage = $"Tu comentario en \"{creationTitle}\" alcanzó {totalLikes} me gusta.";

			var alreadyNotified = await dbContext.Notifications.AnyAsync(notification =>
				notification.UserId == commentAuthorId &&
				notification.Type == "popularity_milestone" &&
				notification.TargetType == "comment" &&
				notification.TargetId == commentId &&
				notification.Message == milestoneMessage
			);

			if (!alreadyNotified)
			{
				dbContext.Notifications.Add(new Notification
				{
					UserId = commentAuthorId,
					ActorId = null,
					Type = "popularity_milestone",
					Title = milestoneTitle,
					Message = milestoneMessage,
					TargetType = "comment",
					TargetId = commentId,
					Link = link
				});
			}
		}

		await dbContext.SaveChangesAsync();
	}

	/// <summary>
	/// Notifies a user when someone starts following them.
	/// </summary>
	public async Task NotifyFollow(int followerId, int followedId)
	{
		if (followerId == followedId)
		{
			return;
		}

		var alreadyNotified = await dbContext.Notifications.AnyAsync(notification =>
			notification.UserId == followedId &&
			notification.ActorId == followerId &&
			notification.Type == "follow" &&
			!notification.IsRead
		);

		if (alreadyNotified)
		{
			return;
		}

		var followerUsername = await dbContext.Users
			.Where(user => user.Id == followerId)
			.Select(user => user.Username)
			.FirstOrDefaultAsync()
			?? "Alguien";

		dbContext.Notifications.Add(new Notification
		{
			UserId = followedId,
			ActorId = followerId,
			Type = "follow",
			Title = "Nuevo seguidor",
			Message = $"@{followerUsername} comenzó a seguirte.",
			TargetType = "user",
			TargetId = followerId,
			Link = $"/profile/{followerId}"
		});

		await dbContext.SaveChangesAsync();
	}

	/// <summary>
	/// Notifies followers when a creator publishes a public animation, and records a trending/featured
	/// notice if it enters the top feed positions.
	/// </summary>
	public async Task NotifyFollowersOfPublicCreation(int authorId, int creationId, string creationTitle)
	{
		var authorUsername = await dbContext.Users
			.Where(user => user.Id == authorId)
			.Select(user => user.Username)
			.FirstOrDefaultAsync()
			?? "Un creador";

		var followerIds = await dbContext.Follows
			.Where(follow => follow.FollowedId == authorId)
			.Select(follow => follow.FollowerId)
			.ToListAsync();

		var link = $"/animation/{creationId}";

		foreach (var followerId in followerIds)
		{
			dbContext.Notifications.Add(new Notification
			{
				UserId = followerId,
				ActorId = authorId,
				Type = "followed_creation",
				Title = "Nueva animación de alguien que sigues",
				Message = $"@{authorUsername} publicó \"{creationTitle}\".",
				TargetType = "creation",
				TargetId = creationId,
				Link = link
			});
		}

		// Notify the author when their public creation enters the top 5 of the feed
		var topIds = await dbContext.Creations
			.Where(creation => creation.IsPublic)
			.OrderByDescending(creation => creation.CreatedAt)
			.ThenByDescending(creation => creation.Id)
			.Take(5)
			.Select(creation => creation.Id)
			.ToListAsync();

		if (topIds.Contains(creationId))
		{
			var alreadyFeatured = await dbContext.Notifications.AnyAsync(notification =>
				notification.UserId == authorId &&
				notification.Type == "trending_creation" &&
				notification.TargetType == "creation" &&
				notification.TargetId == creationId
			);

			if (!alreadyFeatured)
			{
				dbContext.Notifications.Add(new Notification
				{
					UserId = authorId,
					ActorId = null,
					Type = "trending_creation",
					Title = "Animación destacada en el feed",
					Message = $"Tu animación \"{creationTitle}\" ya aparece en los primeros lugares del feed.",
					TargetType = "creation",
					TargetId = creationId,
					Link = link
				});
			}
		}

		if (followerIds.Count > 0 || topIds.Contains(creationId))
		{
			await dbContext.SaveChangesAsync();
		}
	}

	/// <summary>
	/// Notifies the reporter when an administrator reviews, resolves, or dismisses their report.
	/// </summary>
	public async Task NotifyReportStatus(int reportingUserId, int adminId, int reportId, string status, string? note)
	{
		var statusLabel = status switch
		{
			"reviewed" => "revisado",
			"resolved" => "resuelto",
			"dismissed" => "descartado",
			_ => status
		};

		var extra = string.IsNullOrWhiteSpace(note) ? string.Empty : $" Nota: {note.Trim()}";

		dbContext.Notifications.Add(new Notification
		{
			UserId = reportingUserId,
			ActorId = adminId,
			Type = "report_status",
			Title = "Actualización de tu reporte",
			Message = $"Tu reporte #{reportId} fue marcado como {statusLabel}.{extra}",
			TargetType = "report",
			TargetId = reportId,
			Link = "/home"
		});

		await dbContext.SaveChangesAsync();
	}

	/// <summary>
	/// Notifies a user when an administrator hides or deletes their content, including the reason.
	/// </summary>
	public async Task NotifyModeration(int targetUserId, int adminId, string targetType, int targetId, string action, string reason)
	{
		var actionLabel = action == "hide" ? "ocultada" : "eliminada";
		var itemLabel = targetType == "comment" ? "Tu comentario fue eliminado" : $"Tu animación fue {actionLabel}";

		dbContext.Notifications.Add(new Notification
		{
			UserId = targetUserId,
			ActorId = adminId,
			Type = "moderation_notice",
			Title = "Aviso de moderación",
			Message = $"{itemLabel} por un administrador. Motivo: {reason}",
			TargetType = targetType,
			TargetId = targetId,
			Link = "/profile"
		});

		await dbContext.SaveChangesAsync();
	}

	private async Task<List<int>> ResolveMentionedUserIds(string content, int excludeUserId)
	{
		var matches = MentionRegex().Matches(content);

		if (matches.Count == 0)
		{
			return [];
		}

		var usernames = matches
			.Select(match => match.Groups[1].Value.ToLowerInvariant())
			.Distinct()
			.ToList();

		return await dbContext.Users
			.Where(user =>
				user.Id != excludeUserId &&
				usernames.Contains(user.Username.ToLower())
			)
			.Select(user => user.Id)
			.ToListAsync();
	}

	[GeneratedRegex(@"@([A-Za-z0-9_.-]{2,32})", RegexOptions.Compiled)]
	private static partial Regex MentionRegex();
}
