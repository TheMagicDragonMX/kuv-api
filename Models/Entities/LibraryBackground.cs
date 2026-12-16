using kuv_api.Models.Entities.Base;

namespace kuv_api.Models.Entities;

/// <summary>
/// A background of the library: a picture behind the objects that a program can switch to. Like the objects
/// (<see cref="LibraryObject"/>), most belong to a creation: they are the backgrounds of its environment, kept here so a
/// user can reuse the ones of all their creations. The program file stays the source of truth, and saving a creation
/// brings its rows in line with it (see <see cref="Services.BackgroundLibraryService.SyncCreation"/>). A background
/// without a creation is a common one, offered to every user and managed by the super admins.
/// </summary>
public class LibraryBackground : BaseEntity, ICreatedAt, IUpdatedAt
{
	/// <summary>
	/// The creation whose environment has this background, or null for a common background.
	/// </summary>
	public int? CreationId { get; set; }

	/// <summary>
	/// Navigation property to the creation, or null for a common background.
	/// </summary>
	public Creation? Creation { get; set; }

	/// <summary>
	/// The id of the background inside its environment, which stays the same when it is renamed. Common backgrounds
	/// get one too.
	/// </summary>
	public required string BackgroundId { get; set; }

	/// <summary>
	/// The name of the background.
	/// </summary>
	public required string Name { get; set; }

	/// <summary>
	/// Where the background is in the list of its environment (0 is the first one), so the library shows them in the
	/// same order. Common backgrounds are sorted by it too.
	/// </summary>
	public required int Position { get; set; }

	/// <summary>
	/// The drawing of the background, as JSON: its <c>pictures</c>, each with the faces that show it, and its
	/// <c>design</c> (how it was made) when it has one. Its format is <c>Schemas/background-drawing.schema.json</c>.
	/// </summary>
	public required string Drawing { get; set; }

	/// <summary>
	/// When the background was first stored.
	/// </summary>
	public DateTime CreatedAt { get; set; }

	/// <summary>
	/// When the background last changed.
	/// </summary>
	public DateTime UpdatedAt { get; set; }
}
