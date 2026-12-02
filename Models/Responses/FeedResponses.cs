namespace kuv_api.Models.Responses;

/// <summary>
/// A creation as the feed shows it: what a card needs, with its author.
/// </summary>
/// <param name="Id">
/// Identifier of the creation.
/// </param>
/// <param name="Title">
/// Title of the creation.
/// </param>
/// <param name="Description">
/// What its author wrote about it, or null when they wrote nothing.
/// </param>
/// <param name="AuthorId">
/// Identifier of the user who made it.
/// </param>
/// <param name="AuthorUsername">
/// Username of the user who made it.
/// </param>
/// <param name="AuthorPhoto">
/// Where the profile picture of the author can be fetched from (a path on this API), or null when they have none.
/// </param>
/// <param name="HasVideo">
/// Whether the creation has a video, which is served at <c>/creations/{id}/video</c>.
/// </param>
/// <param name="CreatedAt">
/// When the creation was created.
/// </param>
/// <param name="Likes">
/// How many users liked it, the viewer included.
/// </param>
/// <param name="LikedByViewer">
/// Whether the signed-in user liked it.
/// </param>
public sealed record FeedCreationResponse(
    int Id,
    string Title,
    string? Description,
    int AuthorId,
    string AuthorUsername,
    string? AuthorPhoto,
    bool HasVideo,
    DateTime CreatedAt,
    int Likes,
    bool LikedByViewer
);
