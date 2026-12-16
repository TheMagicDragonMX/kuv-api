using System.Text.Json.Nodes;

namespace kuv_api.Models.Requests;

/// <summary>
/// A common background, as a super admin creates or changes it.
/// </summary>
public sealed class CommonBackgroundRequest
{
	/// <summary>
	/// The name of the background.
	/// </summary>
	public required string Name { get; set; }

	/// <summary>
	/// Its drawing: <c>pictures</c>, and its <c>design</c> when it has one, as defined by
	/// <c>Schemas/background-drawing.schema.json</c>.
	/// </summary>
	public required JsonObject Drawing { get; set; }
}
