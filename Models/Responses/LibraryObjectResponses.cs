using System.Text.Json.Nodes;

namespace kuv_api.Models.Responses;

/// <summary>
/// An object of the library.
/// </summary>
/// <param name="Id">
/// Identifier of the row of the library.
/// </param>
/// <param name="ObjectId">
/// The id of the object inside its program, which stays the same when it is renamed.
/// </param>
/// <param name="Name">
/// The name of the object.
/// </param>
/// <param name="Drawing">
/// Its drawing: <c>color</c>, and <c>pixels</c> and <c>costumes</c> when it has them.
/// </param>
/// <param name="UpdatedAt">
/// When the object last changed.
/// </param>
public sealed record LibraryObjectResponse(
	int Id,
	string ObjectId,
	string Name,
	JsonNode Drawing,
	DateTime UpdatedAt
);

/// <summary>
/// The objects of one creation, as the library groups them.
/// </summary>
/// <param name="CreationId">
/// Identifier of the creation.
/// </param>
/// <param name="Title">
/// Title of the creation.
/// </param>
/// <param name="Objects">
/// Its objects, in the order of its program.
/// </param>
public sealed record CreationObjectsResponse(
	int CreationId,
	string Title,
	List<LibraryObjectResponse> Objects
);
