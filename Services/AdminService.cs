using kuv_api.Data;
using kuv_api.Models.Exceptions;
using kuv_api.Models.Requests;
using kuv_api.Models.Responses;
using Microsoft.EntityFrameworkCore;

namespace kuv_api.Services;

/// <summary>
/// What only super admins can do (<see cref="Models.Entities.User.IsSuperAdmin"/>). Every method checks the viewer
/// first, then does the work through the service it belongs to.
/// </summary>
public sealed class AdminService(KuvDbContext dbContext, CreationService creationService, NotificationService notifications, LibraryService library, BackgroundLibraryService backgrounds)
{
    private readonly KuvDbContext dbContext = dbContext;

    private readonly LibraryService library = library;

    private readonly BackgroundLibraryService backgrounds = backgrounds;

    private readonly CreationService creationService = creationService;

    private readonly NotificationService notifications = notifications;

    /// <summary>
    /// Every creation of every user, the most recent first.
    /// </summary>
    /// <param name="viewerId">
    /// The signed-in user.
    /// </param>
    /// <exception cref="ForbiddenException">
    /// The viewer is not a super admin.
    /// </exception>
    public async Task<List<AdminCreationResponse>> GetAllCreations(int viewerId)
    {
        await RequireSuperAdmin(viewerId);

        return await creationService.GetAllCreations();
    }

    /// <summary>
    /// Replaces the preview (the two videos) of any creation, whoever owns it.
    /// </summary>
    /// <param name="viewerId">
    /// The signed-in user.
    /// </param>
    /// <param name="creationId">
    /// The creation whose preview is replaced.
    /// </param>
    /// <param name="request">
    /// The two videos.
    /// </param>
    /// <exception cref="ForbiddenException">
    /// The viewer is not a super admin.
    /// </exception>
    /// <exception cref="NotFoundException">
    /// The creation does not exist.
    /// </exception>
    /// <exception cref="BadRequestException">
    /// A video is missing.
    /// </exception>
    public async Task<CreationResponse> SetPreview(int viewerId, int creationId, SetPreviewRequest request)
    {
        await RequireSuperAdmin(viewerId);

        return await creationService.SetPreview(creationId, request);
    }

    /// <summary>
    /// Lists moderation reports, optionally filtered by status.
    /// </summary>
    public async Task<List<ReportResponse>> GetReports(int viewerId, string? status = null)
    {
        await RequireSuperAdmin(viewerId);

        var query = dbContext.Reports.AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalized = status.Trim().ToLowerInvariant();
            query = query.Where(report => report.Status == normalized);
        }

        return await query
            .OrderByDescending(report => report.CreatedAt)
            .ThenByDescending(report => report.Id)
            .Select(report => new ReportResponse(
                report.Id,
                report.TargetType,
                report.TargetId,
                report.ReportedUserId,
                report.Category,
                report.Details,
                report.Status,
                report.CreatedAt
            ))
            .ToListAsync();
    }

    /// <summary>
    /// Updates the review status of a report and notifies the user who submitted it.
    /// </summary>
    /// <exception cref="BadRequestException">
    /// The status is not valid.
    /// </exception>
    /// <exception cref="NotFoundException">
    /// The report does not exist.
    /// </exception>
    public async Task<ReportResponse> UpdateReportStatus(int viewerId, int reportId, UpdateReportStatusRequest request)
    {
        await RequireSuperAdmin(viewerId);

        var status = request.Status?.Trim().ToLowerInvariant() ?? string.Empty;

        if (status is not ("reviewed" or "resolved" or "dismissed"))
        {
            throw new BadRequestException("El estado del reporte debe ser reviewed, resolved o dismissed.");
        }

        var report = await dbContext.Reports.FirstOrDefaultAsync(item => item.Id == reportId)
            ?? throw new NotFoundException("El reporte no existe.");

        report.Status = status;
        await dbContext.SaveChangesAsync();

        await notifications.NotifyReportStatus(report.ReportingUserId, viewerId, report.Id, status, request.Note);

        return new ReportResponse(
            report.Id,
            report.TargetType,
            report.TargetId,
            report.ReportedUserId,
            report.Category,
            report.Details,
            report.Status,
            report.CreatedAt
        );
    }

    /// <summary>
    /// Hides or deletes a creation for moderation reasons and notifies its owner.
    /// </summary>
    public async Task ModerateCreation(int viewerId, int creationId, ModerateContentRequest request)
    {
        await RequireSuperAdmin(viewerId);

        var action = request.Action?.Trim().ToLowerInvariant() ?? string.Empty;
        var reason = request.Reason?.Trim() ?? string.Empty;

        if (action is not ("hide" or "delete"))
        {
            throw new BadRequestException("La acción debe ser hide o delete.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new BadRequestException("Debes indicar el motivo de la moderación.");
        }

        var creation = await dbContext.Creations.FirstOrDefaultAsync(item => item.Id == creationId)
            ?? throw new NotFoundException("La creación no existe.");

        var ownerId = creation.UserId;

        if (action == "hide")
        {
            creation.IsPublic = false;
            await dbContext.SaveChangesAsync();
        }
        else
        {
            dbContext.Creations.Remove(creation);
            await dbContext.SaveChangesAsync();
        }

        await notifications.NotifyModeration(ownerId, viewerId, "creation", creationId, action, reason);
    }

    /// <summary>
    /// Deletes a comment for moderation reasons and notifies its author.
    /// </summary>
    public async Task ModerateComment(int viewerId, int commentId, ModerateContentRequest request)
    {
        await RequireSuperAdmin(viewerId);

        var reason = request.Reason?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new BadRequestException("Debes indicar el motivo de la moderación.");
        }

        var comment = await dbContext.Comments.FirstOrDefaultAsync(item => item.Id == commentId)
            ?? throw new NotFoundException("El comentario no existe.");

        var ownerId = comment.UserId;
        dbContext.Comments.Remove(comment);
        await dbContext.SaveChangesAsync();

        await notifications.NotifyModeration(ownerId, viewerId, "comment", commentId, "delete", reason);
    }

    /// <summary>
    /// The common objects of the library, in their order.
    /// </summary>
    /// <param name="viewerId">
    /// The signed-in user.
    /// </param>
    /// <exception cref="ForbiddenException">
    /// The viewer is not a super admin.
    /// </exception>
    public async Task<List<LibraryObjectResponse>> GetCommonObjects(int viewerId)
    {
        await RequireSuperAdmin(viewerId);

        return await library.GetCommonObjects();
    }

    /// <summary>
    /// Adds a common object to the library.
    /// </summary>
    /// <param name="viewerId">
    /// The signed-in user.
    /// </param>
    /// <param name="request">
    /// Its name and drawing.
    /// </param>
    /// <exception cref="ForbiddenException">
    /// The viewer is not a super admin.
    /// </exception>
    /// <exception cref="BadRequestException">
    /// The name is empty or too long, or the drawing is not valid.
    /// </exception>
    public async Task<LibraryObjectResponse> CreateCommonObject(int viewerId, CommonObjectRequest request)
    {
        await RequireSuperAdmin(viewerId);

        return await library.CreateCommonObject(request);
    }

    /// <summary>
    /// Changes the name and drawing of a common object.
    /// </summary>
    /// <param name="viewerId">
    /// The signed-in user.
    /// </param>
    /// <param name="id">
    /// The row of the object.
    /// </param>
    /// <param name="request">
    /// Its new name and drawing.
    /// </param>
    /// <exception cref="ForbiddenException">
    /// The viewer is not a super admin.
    /// </exception>
    /// <exception cref="NotFoundException">
    /// There is no common object with that id.
    /// </exception>
    /// <exception cref="BadRequestException">
    /// The name is empty or too long, or the drawing is not valid.
    /// </exception>
    public async Task<LibraryObjectResponse> UpdateCommonObject(int viewerId, int id, CommonObjectRequest request)
    {
        await RequireSuperAdmin(viewerId);

        return await library.UpdateCommonObject(id, request);
    }

    /// <summary>
    /// Deletes a common object. Creations that copied it keep their copy.
    /// </summary>
    /// <param name="viewerId">
    /// The signed-in user.
    /// </param>
    /// <param name="id">
    /// The row of the object.
    /// </param>
    /// <exception cref="ForbiddenException">
    /// The viewer is not a super admin.
    /// </exception>
    /// <exception cref="NotFoundException">
    /// There is no common object with that id.
    /// </exception>
    public async Task DeleteCommonObject(int viewerId, int id)
    {
        await RequireSuperAdmin(viewerId);
        await library.DeleteCommonObject(id);
    }

    /// <summary>
    /// The common backgrounds of the library, in their order.
    /// </summary>
    /// <param name="viewerId">
    /// The signed-in user.
    /// </param>
    /// <exception cref="ForbiddenException">
    /// The viewer is not a super admin.
    /// </exception>
    public async Task<List<LibraryBackgroundResponse>> GetCommonBackgrounds(int viewerId)
    {
        await RequireSuperAdmin(viewerId);

        return await backgrounds.GetCommonBackgrounds();
    }

    /// <summary>
    /// Adds a common background to the library.
    /// </summary>
    /// <param name="viewerId">
    /// The signed-in user.
    /// </param>
    /// <param name="request">
    /// Its name and drawing.
    /// </param>
    /// <exception cref="ForbiddenException">
    /// The viewer is not a super admin.
    /// </exception>
    /// <exception cref="BadRequestException">
    /// The name is empty or too long, or the drawing is not valid.
    /// </exception>
    public async Task<LibraryBackgroundResponse> CreateCommonBackground(int viewerId, CommonBackgroundRequest request)
    {
        await RequireSuperAdmin(viewerId);

        return await backgrounds.CreateCommonBackground(request);
    }

    /// <summary>
    /// Changes the name and drawing of a common background.
    /// </summary>
    /// <param name="viewerId">
    /// The signed-in user.
    /// </param>
    /// <param name="id">
    /// The row of the background.
    /// </param>
    /// <param name="request">
    /// Its new name and drawing.
    /// </param>
    /// <exception cref="ForbiddenException">
    /// The viewer is not a super admin.
    /// </exception>
    /// <exception cref="NotFoundException">
    /// There is no common background with that id.
    /// </exception>
    /// <exception cref="BadRequestException">
    /// The name is empty or too long, or the drawing is not valid.
    /// </exception>
    public async Task<LibraryBackgroundResponse> UpdateCommonBackground(int viewerId, int id, CommonBackgroundRequest request)
    {
        await RequireSuperAdmin(viewerId);

        return await backgrounds.UpdateCommonBackground(id, request);
    }

    /// <summary>
    /// Deletes a common background. Creations that copied it keep their copy.
    /// </summary>
    /// <param name="viewerId">
    /// The signed-in user.
    /// </param>
    /// <param name="id">
    /// The row of the background.
    /// </param>
    /// <exception cref="ForbiddenException">
    /// The viewer is not a super admin.
    /// </exception>
    /// <exception cref="NotFoundException">
    /// There is no common background with that id.
    /// </exception>
    public async Task DeleteCommonBackground(int viewerId, int id)
    {
        await RequireSuperAdmin(viewerId);
        await backgrounds.DeleteCommonBackground(id);
    }

    /// <summary>
    /// Lets only super admins through.
    /// </summary>
    /// <exception cref="ForbiddenException">
    /// The viewer is not a super admin (or no longer exists).
    /// </exception>
    private async Task RequireSuperAdmin(int viewerId)
    {
        if (!await dbContext.Users.AnyAsync(user => user.Id == viewerId && user.IsSuperAdmin))
        {
            throw new ForbiddenException("Solo los super administradores pueden hacer esto.");
        }
    }
}
