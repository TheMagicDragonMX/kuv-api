using kuv_api.Data;
using kuv_api.Models.Entities;
using kuv_api.Models.Exceptions;
using kuv_api.Models.Responses;
using Microsoft.EntityFrameworkCore;

namespace kuv_api.Services;

/// <summary>
/// Builds the categories of the feed (the home page of the web app). Each category is a method that answers the
/// public creations that belong in it. Only public creations are ever shown.
/// </summary>
public sealed class FeedService(KuvDbContext dbContext, ProfilePhotoService photos)
{
    /// <summary>
    /// Most creations a category answers when the caller does not say.
    /// </summary>
    public const int DefaultLimit = 20;

    /// <summary>
    /// Most creations a category answers, whatever the caller asks for.
    /// </summary>
    public const int MaxLimit = 50;

    /// <summary>
    /// Days back the likes count for the most liked of the month: a rolling window, so the category does not empty
    /// out when a new month starts.
    /// </summary>
    public const int MonthDays = 30;

    private readonly KuvDbContext dbContext = dbContext;

    private readonly ProfilePhotoService photos = photos;

    /// <summary>
    /// The newest public creations, the most recent first.
    /// </summary>
    /// <param name="viewerId">
    /// Identifier of the signed-in user, to say which of them they liked.
    /// </param>
    /// <param name="limit">
    /// How many to answer at most. It is kept between 1 and <see cref="MaxLimit"/>.
    /// </param>
    /// <returns>
    /// The creations, newest first.
    /// </returns>
    public async Task<List<FeedCreationResponse>> NewCreations(int viewerId, int limit)
    {
        return await Answer(viewerId, Newest(PublicCreations()), Clamp(limit));
    }

    /// <summary>
    /// The public creations most liked of the month: by the likes they got in the last <see cref="MonthDays"/> days,
    /// the most liked first. Only the ones liked in those days are in it; ties go to the newest.
    /// </summary>
    /// <param name="viewerId">
    /// Identifier of the signed-in user, to say which of them they liked.
    /// </param>
    /// <param name="limit">
    /// How many to answer at most. It is kept between 1 and <see cref="MaxLimit"/>.
    /// </param>
    /// <returns>
    /// The creations, most liked in the last days first.
    /// </returns>
    public async Task<List<FeedCreationResponse>> MonthCreations(int viewerId, int limit)
    {
        var start = DateTime.UtcNow.AddDays(-MonthDays);

        var creations = PublicCreations()
            .Select(creation => new
            {
                Creation = creation,
                Likes = dbContext.CreationLikes.Count(like =>
                    like.CreationId == creation.Id &&
                    like.CreatedAt >= start
                )
            })
            .Where(ranked => ranked.Likes > 0)
            .OrderByDescending(ranked => ranked.Likes)
            .ThenByDescending(ranked => ranked.Creation.CreatedAt)
            .ThenByDescending(ranked => ranked.Creation.Id)
            .Select(ranked => ranked.Creation);

        return await Answer(viewerId, creations, Clamp(limit));
    }

    /// <summary>
    /// The public creations most liked ever, the most liked first. Only the ones with a like are in it; ties go to the
    /// newest.
    /// </summary>
    /// <param name="viewerId">
    /// Identifier of the signed-in user, to say which of them they liked.
    /// </param>
    /// <param name="limit">
    /// How many to answer at most. It is kept between 1 and <see cref="MaxLimit"/>.
    /// </param>
    /// <returns>
    /// The creations, most liked first.
    /// </returns>
    public async Task<List<FeedCreationResponse>> AllTimeCreations(int viewerId, int limit)
    {
        var creations = PublicCreations()
            .Select(creation => new
            {
                Creation = creation,
                Likes = dbContext.CreationLikes.Count(like => like.CreationId == creation.Id)
            })
            .Where(ranked => ranked.Likes > 0)
            .OrderByDescending(ranked => ranked.Likes)
            .ThenByDescending(ranked => ranked.Creation.CreatedAt)
            .ThenByDescending(ranked => ranked.Creation.Id)
            .Select(ranked => ranked.Creation);

        return await Answer(viewerId, creations, Clamp(limit));
    }

    /// <summary>
    /// The newest public creations of the users the signed-in user follows, the most recent first.
    /// </summary>
    /// <param name="viewerId">
    /// Identifier of the signed-in user, whose follows choose the authors and who is told which of them they liked.
    /// </param>
    /// <param name="limit">
    /// How many to answer at most. It is kept between 1 and <see cref="MaxLimit"/>.
    /// </param>
    /// <returns>
    /// The creations, newest first.
    /// </returns>
    public async Task<List<FeedCreationResponse>> FollowingCreations(int viewerId, int limit)
    {
        var creations = PublicCreations().Where(creation => dbContext.Follows.Any(follow =>
            follow.FollowerId == viewerId &&
            follow.FollowedId == creation.UserId
        ));

        return await Answer(viewerId, Newest(creations), Clamp(limit));
    }

    /// <summary>
    /// The top creation: the one the home page shows above the categories, bigger than the rest. For now it is the
    /// newest public creation.
    /// </summary>
    /// <param name="viewerId">
    /// Identifier of the signed-in user, to say whether they liked it.
    /// </param>
    /// <returns>
    /// The top creation, or null when there is no public creation yet.
    /// </returns>
    public async Task<FeedCreationResponse?> TopCreation(int viewerId)
    {
        var creations = await Answer(viewerId, Newest(PublicCreations()), 1);

        return creations.FirstOrDefault();
    }

    /// <summary>
    /// One creation as the feed shows it, whether it is public or not: who may see it is up to the caller.
    /// </summary>
    /// <param name="viewerId">
    /// Identifier of the signed-in user, to say whether they liked it.
    /// </param>
    /// <param name="creationId">
    /// Identifier of the creation.
    /// </param>
    /// <returns>
    /// The creation with its author and its likes.
    /// </returns>
    /// <exception cref="NotFoundException">
    /// The creation does not exist.
    /// </exception>
    public async Task<FeedCreationResponse> Describe(int viewerId, int creationId)
    {
        var creations = await Answer(viewerId, dbContext.Creations.Where(creation => creation.Id == creationId), 1);

        return creations.FirstOrDefault() ?? throw new NotFoundException($"Creation {creationId} was not found.");
    }

    /// <summary>
    /// A limit asked for, kept between 1 and <see cref="MaxLimit"/>.
    /// </summary>
    private static int Clamp(int limit)
    {
        return Math.Clamp(limit, 1, MaxLimit);
    }

    /// <summary>
    /// The creations the feed may show: only public ones.
    /// </summary>
    private IQueryable<Creation> PublicCreations()
    {
        return dbContext.Creations.Where(creation => creation.IsPublic);
    }

    /// <summary>
    /// Creations in order, the most recent first.
    /// </summary>
    private static IQueryable<Creation> Newest(IQueryable<Creation> creations)
    {
        return creations
            .OrderByDescending(creation => creation.CreatedAt)
            .ThenByDescending(creation => creation.Id);
    }

    /// <summary>
    /// The first creations of a query, in its order, as the feed shows them: with the picture of each author, their
    /// likes and whether the viewer liked them.
    /// </summary>
    /// <param name="viewerId">
    /// Identifier of the signed-in user, to say which of them they liked.
    /// </param>
    /// <param name="creations">
    /// The creations, already filtered and in order.
    /// </param>
    /// <param name="count">
    /// How many to answer at most.
    /// </param>
    /// <returns>
    /// The creations, in the order of the query.
    /// </returns>
    private async Task<List<FeedCreationResponse>> Answer(int viewerId, IQueryable<Creation> creations, int count)
    {
        var rows = await creations
            .Take(count)
            .Select(creation => new
            {
                creation.Id,
                creation.Title,
                creation.Description,
                creation.UserId,
                creation.User.Username,
                creation.HasVideo,
                creation.CreatedAt,
                Likes = dbContext.CreationLikes.Count(like => like.CreationId == creation.Id),
                LikedByViewer = dbContext.CreationLikes.Any(like =>
                    like.CreationId == creation.Id &&
                    like.UserId == viewerId
                )
            })
            .ToListAsync();

        // One lookup per author, not per creation: an author can have several in the list
        var authors = rows.Select(row => row.UserId).Distinct().ToList();
        var urls = new Dictionary<int, string?>();

        foreach (var authorId in authors)
        {
            urls[authorId] = await photos.UrlFor(authorId);
        }

        return rows
            .Select(row => new FeedCreationResponse(
                row.Id,
                row.Title,
                row.Description,
                row.UserId,
                row.Username,
                urls[row.UserId],
                row.HasVideo,
                row.CreatedAt,
                row.Likes,
                row.LikedByViewer
            ))
            .ToList();
    }
}
