using kuv_api.Models.Entities.Base;

namespace kuv_api.Models.Entities;

/// <summary>
/// An object of the library: a pixel drawing a program can start with. Most belong to a creation: they are the
/// objects of its program, kept here so a user can see and reuse the objects of all their creations at once. The
/// program file stays the source of truth, and saving a creation brings its rows in line with it (see
/// <see cref="Services.LibraryService.SyncCreation"/>). An object without a creation is a common one, offered to every
/// user and managed by the super admins.
/// </summary>
public class LibraryObject : BaseEntity, ICreatedAt, IUpdatedAt
{
	/// <summary>
	/// The creation whose program has this object, or null for a common object.
	/// </summary>
	public int? CreationId { get; set; }

	/// <summary>
	/// Navigation property to the creation, or null for a common object.
	/// </summary>
	public Creation? Creation { get; set; }

	/// <summary>
	/// The id of the object inside its program (the <c>id</c> of its <c>create</c> block), which stays the same when
	/// the object is renamed. Common objects get one too, so a copy can say where it came from.
	/// </summary>
	public required string ObjectId { get; set; }

	/// <summary>
	/// The name of the object.
	/// </summary>
	public required string Name { get; set; }

	/// <summary>
	/// Where the object is in the list of objects of its program (0 is the first one, drawn at the back), so the
	/// library shows them in the same order. Common objects are sorted by it too.
	/// </summary>
	public required int Position { get; set; }

	/// <summary>
	/// The drawing of the object, as JSON: its <c>color</c>, and its <c>pixels</c> and <c>costumes</c> when it has
	/// them, the same fields as in its <c>create</c> block. Where the object starts on the cube belongs to its program,
	/// so it is not here. Its format is <c>Schemas/object-drawing.schema.json</c>.
	/// </summary>
	public required string Drawing { get; set; }

	/// <summary>
	/// When the object was first stored.
	/// </summary>
	public DateTime CreatedAt { get; set; }

	/// <summary>
	/// When the object last changed.
	/// </summary>
	public DateTime UpdatedAt { get; set; }
}
