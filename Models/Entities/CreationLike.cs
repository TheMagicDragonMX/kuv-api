using kuv_api.Models.Entities.Base;

namespace kuv_api.Models.Entities;

/// <summary>
/// A like given by a user to a creation. The pair is the key, so a user likes a creation at most once.
/// </summary>
public class CreationLike : ICreatedAt
{
	/// <summary>
	/// Identifier of the liked creation.
	/// </summary>
	public required int CreationId { get; set; }

	/// <summary>
	/// Navigation property to the liked creation.
	/// </summary>
	public Creation Creation { get; set; } = null!;

	/// <summary>
	/// Identifier of the user who liked the creation.
	/// </summary>
	public required int UserId { get; set; }

	/// <summary>
	/// Navigation property to the user who liked the creation.
	/// </summary>
	public User User { get; set; } = null!;

	/// <summary>
	/// When the like was given.
	/// </summary>
	public DateTime CreatedAt { get; set; }
}
