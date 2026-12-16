using System.Text.Json.Nodes;

namespace kuv_api.Models.Responses;

/// <summary>
/// A background of the library.
/// </summary>
/// <param name="Id">
/// Identifier of the row of the library.
/// </param>
/// <param name="BackgroundId">
/// The id of the background inside its environment, which stays the same when it is renamed.
/// </param>
/// <param name="Name">
/// The name of the background.
/// </param>
/// <param name="Drawing">
/// Its drawing: <c>pictures</c>, and its <c>design</c> when it has one.
/// </param>
/// <param name="UpdatedAt">
/// When the background last changed.
/// </param>
public sealed record LibraryBackgroundResponse(
	int Id,
	string BackgroundId,
	string Name,
	JsonNode Drawing,
	DateTime UpdatedAt
);

/// <summary>
/// The backgrounds of one creation, as the library groups them.
/// </summary>
/// <param name="CreationId">
/// Identifier of the creation.
/// </param>
/// <param name="Title">
/// Title of the creation.
/// </param>
/// <param name="Backgrounds">
/// Its backgrounds, in the order of its environment.
/// </param>
public sealed record CreationBackgroundsResponse(
	int CreationId,
	string Title,
	List<LibraryBackgroundResponse> Backgrounds
);
