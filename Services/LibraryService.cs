using System.Text.Json.Nodes;
using kuv_api.Data;
using kuv_api.Models.Entities;
using kuv_api.Models.Exceptions;
using kuv_api.Models.Requests;
using kuv_api.Models.Responses;
using Microsoft.EntityFrameworkCore;

namespace kuv_api.Services;

/// <summary>
/// The library of objects (<see cref="LibraryObject"/>): the objects of the creations of each user, kept in line with
/// their programs, and the common objects the super admins manage.
/// </summary>
public sealed class LibraryService(KuvDbContext db, ObjectDrawingValidator validator)
{
	private readonly KuvDbContext db = db;

	private readonly ObjectDrawingValidator validator = validator;

	/// <summary>
	/// The fields of a <c>create</c> block that make the drawing of an object.
	/// </summary>
	private static readonly string[] DrawingFields = ["color", "pixels", "costumes"];

	/// <summary>
	/// The longest id an object may have.
	/// </summary>
	private const int MaxObjectIdLength = 64;

	/// <summary>
	/// The longest name an object may have.
	/// </summary>
	private const int MaxNameLength = 64;

	/// <summary>
	/// Brings the objects of a creation in the library in line with its program file: the objects of the program
	/// that are new get a row, the ones that changed have their row updated and the rows of objects that are no
	/// longer in the program are deleted. Objects without an <c>id</c> (programs saved before objects had one) are
	/// left out. The changes are only tracked: whoever calls it saves them.
	/// </summary>
	/// <param name="creationId">
	/// The creation, already stored.
	/// </param>
	/// <param name="programFile">
	/// Its validated program file.
	/// </param>
	/// <exception cref="BadRequestException">
	/// An object has an id, a name or a drawing that is not valid.
	/// </exception>
	public async Task SyncCreation(int creationId, JsonNode programFile)
	{
		var incoming = ObjectsOf(programFile);
		var stored = await db.LibraryObjects.Where(libraryObject => libraryObject.CreationId == creationId).ToListAsync();

		foreach (var libraryObject in stored.Where(libraryObject => !incoming.ContainsKey(libraryObject.ObjectId)))
		{
			db.LibraryObjects.Remove(libraryObject);
		}

		foreach (var (objectId, (name, position, drawing)) in incoming)
		{
			var libraryObject = stored.FirstOrDefault(libraryObject => libraryObject.ObjectId == objectId);

			if (libraryObject is null)
			{
				db.LibraryObjects.Add(new LibraryObject
				{
					CreationId = creationId,
					ObjectId = objectId,
					Name = name,
					Position = position,
					Drawing = drawing,
				});

				continue;
			}

			// Only what changed is set, so an object that did not change keeps its update time
			if (libraryObject.Name != name)
			{
				libraryObject.Name = name;
			}

			if (libraryObject.Position != position)
			{
				libraryObject.Position = position;
			}

			if (!JsonNode.DeepEquals(JsonNode.Parse(libraryObject.Drawing), JsonNode.Parse(drawing)))
			{
				libraryObject.Drawing = drawing;
			}
		}
	}

	/// <summary>
	/// The objects of every creation of a user, grouped by creation: the creation changed last first, and the objects
	/// of each one in the order of its program. Creations without objects are left out.
	/// </summary>
	/// <param name="userId">
	/// The user.
	/// </param>
	public async Task<List<CreationObjectsResponse>> GetUserObjects(int userId)
	{
		var rows = await db.LibraryObjects
			.Where(libraryObject => libraryObject.Creation != null && libraryObject.Creation.UserId == userId)
			.Select(libraryObject => new
			{
				Object = libraryObject,
				CreationId = libraryObject.Creation!.Id,
				libraryObject.Creation.Title,
				libraryObject.Creation.UpdatedAt,
			})
			.ToListAsync();

		return rows
			.GroupBy(row => new { row.CreationId, row.Title, row.UpdatedAt })
			.OrderByDescending(group => group.Key.UpdatedAt)
			.Select(group => new CreationObjectsResponse(
				group.Key.CreationId,
				group.Key.Title,
				group.OrderBy(row => row.Object.Position).Select(row => ToResponse(row.Object)).ToList()
			))
			.ToList();
	}

	/// <summary>
	/// The common objects, in their order.
	/// </summary>
	public async Task<List<LibraryObjectResponse>> GetCommonObjects()
	{
		var objects = await db.LibraryObjects
			.Where(libraryObject => libraryObject.CreationId == null)
			.OrderBy(libraryObject => libraryObject.Position)
			.ThenBy(libraryObject => libraryObject.Id)
			.ToListAsync();

		return objects.Select(ToResponse).ToList();
	}

	/// <summary>
	/// Adds a common object, after the others. Only for super admins: whoever calls it checks that first (see
	/// <see cref="AdminService"/>).
	/// </summary>
	/// <param name="request">
	/// Its name and drawing.
	/// </param>
	/// <exception cref="BadRequestException">
	/// The name is empty or too long, or the drawing is not valid.
	/// </exception>
	public async Task<LibraryObjectResponse> CreateCommonObject(CommonObjectRequest request)
	{
		var name = CheckName(request.Name);
		validator.Validate(request.Drawing, $"El objeto \"{name}\"");

		var last = await db.LibraryObjects
			.Where(libraryObject => libraryObject.CreationId == null)
			.MaxAsync(libraryObject => (int?) libraryObject.Position);

		var libraryObject = new LibraryObject
		{
			ObjectId = Guid.NewGuid().ToString(),
			Name = name,
			Position = (last ?? -1) + 1,
			Drawing = request.Drawing.ToJsonString(),
		};

		db.LibraryObjects.Add(libraryObject);
		await db.SaveChangesAsync();

		return ToResponse(libraryObject);
	}

	/// <summary>
	/// Changes the name and drawing of a common object. Only for super admins: whoever calls it checks that first
	/// (see <see cref="AdminService"/>).
	/// </summary>
	/// <param name="id">
	/// The row of the object.
	/// </param>
	/// <param name="request">
	/// Its new name and drawing.
	/// </param>
	/// <exception cref="NotFoundException">
	/// There is no common object with that id.
	/// </exception>
	/// <exception cref="BadRequestException">
	/// The name is empty or too long, or the drawing is not valid.
	/// </exception>
	public async Task<LibraryObjectResponse> UpdateCommonObject(int id, CommonObjectRequest request)
	{
		var libraryObject = await FindCommonObject(id);
		var name = CheckName(request.Name);
		validator.Validate(request.Drawing, $"El objeto \"{name}\"");

		libraryObject.Name = name;
		libraryObject.Drawing = request.Drawing.ToJsonString();
		await db.SaveChangesAsync();

		return ToResponse(libraryObject);
	}

	/// <summary>
	/// Deletes a common object. Creations that copied it keep their copy. Only for super admins: whoever calls it
	/// checks that first (see <see cref="AdminService"/>).
	/// </summary>
	/// <param name="id">
	/// The row of the object.
	/// </param>
	/// <exception cref="NotFoundException">
	/// There is no common object with that id.
	/// </exception>
	public async Task DeleteCommonObject(int id)
	{
		db.LibraryObjects.Remove(await FindCommonObject(id));
		await db.SaveChangesAsync();
	}

	/// <summary>
	/// The common object with an id.
	/// </summary>
	/// <exception cref="NotFoundException">
	/// There is no common object with that id.
	/// </exception>
	private async Task<LibraryObject> FindCommonObject(int id)
	{
		return await db.LibraryObjects.SingleOrDefaultAsync(libraryObject => libraryObject.Id == id && libraryObject.CreationId == null)
			?? throw new NotFoundException($"Common object {id} was not found.");
	}

	/// <summary>
	/// The objects of a program file that have an id, by id: their name, their place in the list and their drawing as
	/// JSON. When two objects share an id, the first one counts.
	/// </summary>
	/// <exception cref="BadRequestException">
	/// An object has an id, a name or a drawing that is not valid.
	/// </exception>
	private Dictionary<string, (string Name, int Position, string Drawing)> ObjectsOf(JsonNode programFile)
	{
		var objects = new Dictionary<string, (string Name, int Position, string Drawing)>();

		if (programFile["program"]?["objects"] is not JsonArray list)
		{
			return objects;
		}

		for (var position = 0; position < list.Count; position++)
		{
			if (list[position] is not JsonObject block || block["id"] is null)
			{
				continue;
			}

			if (block["id"] is not JsonValue idValue || !idValue.TryGetValue<string>(out var objectId) || string.IsNullOrWhiteSpace(objectId) || objectId.Length > MaxObjectIdLength)
			{
				throw new BadRequestException($"El objeto {position + 1} del programa no tiene un id válido.");
			}

			if (objects.ContainsKey(objectId))
			{
				continue;
			}

			var name = block["name"] is JsonValue nameValue && nameValue.TryGetValue<string>(out var text) ? text : "";
			name = CheckName(name);

			var drawing = new JsonObject();

			foreach (var field in DrawingFields)
			{
				if (block[field] is { } value)
				{
					drawing[field] = value.DeepClone();
				}
			}

			validator.Validate(drawing, $"El objeto \"{name}\"");
			objects[objectId] = (name, position, drawing.ToJsonString());
		}

		return objects;
	}

	/// <summary>
	/// The name of an object, trimmed.
	/// </summary>
	/// <exception cref="BadRequestException">
	/// The name is empty or too long.
	/// </exception>
	private static string CheckName(string name)
	{
		var trimmed = name.Trim();

		if (trimmed.Length == 0)
		{
			throw new BadRequestException("El objeto necesita un nombre.");
		}

		if (trimmed.Length > MaxNameLength)
		{
			throw new BadRequestException($"El nombre de un objeto puede tener hasta {MaxNameLength} caracteres.");
		}

		return trimmed;
	}

	/// <summary>
	/// An object as the endpoints return it.
	/// </summary>
	private static LibraryObjectResponse ToResponse(LibraryObject libraryObject)
	{
		return new LibraryObjectResponse(
			libraryObject.Id,
			libraryObject.ObjectId,
			libraryObject.Name,
			JsonNode.Parse(libraryObject.Drawing) ?? new JsonObject(),
			libraryObject.UpdatedAt
		);
	}
}
