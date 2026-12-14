using System.Text.Json.Nodes;

namespace kuv_api.Models.Requests;

/// <summary>
/// A common object, as a super admin creates or changes it.
/// </summary>
public sealed class CommonObjectRequest
{
	/// <summary>
	/// The name of the object.
	/// </summary>
	public required string Name { get; set; }

	/// <summary>
	/// Its drawing: <c>color</c>, and <c>pixels</c> and <c>costumes</c> when it has them, as defined by
	/// <c>Schemas/object-drawing.schema.json</c>.
	/// </summary>
	public required JsonObject Drawing { get; set; }
}
