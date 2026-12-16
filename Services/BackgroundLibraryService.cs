using System.Text.Json.Nodes;
using kuv_api.Data;
using kuv_api.Models.Entities;
using kuv_api.Models.Exceptions;
using kuv_api.Models.Requests;
using kuv_api.Models.Responses;
using Microsoft.EntityFrameworkCore;

namespace kuv_api.Services;

/// <summary>
/// The library of backgrounds (<see cref="LibraryBackground"/>): the backgrounds of the creations of each user, kept in line with
/// their programs, and the common backgrounds the super admins manage.
/// </summary>
public sealed class BackgroundLibraryService(KuvDbContext db, BackgroundDrawingValidator validator)
{
	private readonly KuvDbContext db = db;

	private readonly BackgroundDrawingValidator validator = validator;

	/// <summary>
	/// The longest id a background may have.
	/// </summary>
	private const int MaxBackgroundIdLength = 64;

	/// <summary>
	/// The longest name a background may have.
	/// </summary>
	private const int MaxNameLength = 64;

	/// <summary>
	/// Brings the backgrounds of a creation in the library in line with its program file: the backgrounds of the program
	/// that are new get a row, the ones that changed have their row updated and the rows of backgrounds that are no
	/// longer in the program are deleted. Backgrounds without an <c>id</c> (programs saved before backgrounds had one) are
	/// left out. The changes are only tracked: whoever calls it saves them.
	/// </summary>
	/// <param name="creationId">
	/// The creation, already stored.
	/// </param>
	/// <param name="programFile">
	/// Its validated program file.
	/// </param>
	/// <exception cref="BadRequestException">
	/// A background has an id, a name or a drawing that is not valid.
	/// </exception>
	public async Task SyncCreation(int creationId, JsonNode programFile)
	{
		var incoming = BackgroundsOf(programFile);
		var stored = await db.LibraryBackgrounds.Where(libraryBackground => libraryBackground.CreationId == creationId).ToListAsync();

		foreach (var libraryBackground in stored.Where(libraryBackground => !incoming.ContainsKey(libraryBackground.BackgroundId)))
		{
			db.LibraryBackgrounds.Remove(libraryBackground);
		}

		foreach (var (backgroundId, (name, position, drawing)) in incoming)
		{
			var libraryBackground = stored.FirstOrDefault(libraryBackground => libraryBackground.BackgroundId == backgroundId);

			if (libraryBackground is null)
			{
				db.LibraryBackgrounds.Add(new LibraryBackground
				{
					CreationId = creationId,
					BackgroundId = backgroundId,
					Name = name,
					Position = position,
					Drawing = drawing,
				});

				continue;
			}

			// Only what changed is set, so a background that did not change keeps its update time
			if (libraryBackground.Name != name)
			{
				libraryBackground.Name = name;
			}

			if (libraryBackground.Position != position)
			{
				libraryBackground.Position = position;
			}

			if (!JsonNode.DeepEquals(JsonNode.Parse(libraryBackground.Drawing), JsonNode.Parse(drawing)))
			{
				libraryBackground.Drawing = drawing;
			}
		}
	}

	/// <summary>
	/// The backgrounds of every creation of a user, grouped by creation: the creation changed last first, and the backgrounds
	/// of each one in the order of its program. Creations without backgrounds are left out.
	/// </summary>
	/// <param name="userId">
	/// The user.
	/// </param>
	public async Task<List<CreationBackgroundsResponse>> GetUserBackgrounds(int userId)
	{
		var rows = await db.LibraryBackgrounds
			.Where(libraryBackground => libraryBackground.Creation != null && libraryBackground.Creation.UserId == userId)
			.Select(libraryBackground => new
			{
				Background = libraryBackground,
				CreationId = libraryBackground.Creation!.Id,
				libraryBackground.Creation.Title,
				libraryBackground.Creation.UpdatedAt,
			})
			.ToListAsync();

		return rows
			.GroupBy(row => new { row.CreationId, row.Title, row.UpdatedAt })
			.OrderByDescending(group => group.Key.UpdatedAt)
			.Select(group => new CreationBackgroundsResponse(
				group.Key.CreationId,
				group.Key.Title,
				group.OrderBy(row => row.Background.Position).Select(row => ToResponse(row.Background)).ToList()
			))
			.ToList();
	}

	/// <summary>
	/// The common backgrounds, in their order.
	/// </summary>
	public async Task<List<LibraryBackgroundResponse>> GetCommonBackgrounds()
	{
		var backgrounds = await db.LibraryBackgrounds
			.Where(libraryBackground => libraryBackground.CreationId == null)
			.OrderBy(libraryBackground => libraryBackground.Position)
			.ThenBy(libraryBackground => libraryBackground.Id)
			.ToListAsync();

		return backgrounds.Select(ToResponse).ToList();
	}

	/// <summary>
	/// Adds a common background, after the others. Only for super admins: whoever calls it checks that first (see
	/// <see cref="AdminService"/>).
	/// </summary>
	/// <param name="request">
	/// Its name and drawing.
	/// </param>
	/// <exception cref="BadRequestException">
	/// The name is empty or too long, or the drawing is not valid.
	/// </exception>
	public async Task<LibraryBackgroundResponse> CreateCommonBackground(CommonBackgroundRequest request)
	{
		var name = CheckName(request.Name);
		validator.Validate(request.Drawing, $"El fondo \"{name}\"");

		var last = await db.LibraryBackgrounds
			.Where(libraryBackground => libraryBackground.CreationId == null)
			.MaxAsync(libraryBackground => (int?) libraryBackground.Position);

		var libraryBackground = new LibraryBackground
		{
			BackgroundId = Guid.NewGuid().ToString(),
			Name = name,
			Position = (last ?? -1) + 1,
			Drawing = request.Drawing.ToJsonString(),
		};

		db.LibraryBackgrounds.Add(libraryBackground);
		await db.SaveChangesAsync();

		return ToResponse(libraryBackground);
	}

	/// <summary>
	/// Changes the name and drawing of a common background. Only for super admins: whoever calls it checks that first
	/// (see <see cref="AdminService"/>).
	/// </summary>
	/// <param name="id">
	/// The row of the background.
	/// </param>
	/// <param name="request">
	/// Its new name and drawing.
	/// </param>
	/// <exception cref="NotFoundException">
	/// There is no common background with that id.
	/// </exception>
	/// <exception cref="BadRequestException">
	/// The name is empty or too long, or the drawing is not valid.
	/// </exception>
	public async Task<LibraryBackgroundResponse> UpdateCommonBackground(int id, CommonBackgroundRequest request)
	{
		var libraryBackground = await FindCommonBackground(id);
		var name = CheckName(request.Name);
		validator.Validate(request.Drawing, $"El fondo \"{name}\"");

		libraryBackground.Name = name;
		libraryBackground.Drawing = request.Drawing.ToJsonString();
		await db.SaveChangesAsync();

		return ToResponse(libraryBackground);
	}

	/// <summary>
	/// Deletes a common background. Creations that copied it keep their copy. Only for super admins: whoever calls it
	/// checks that first (see <see cref="AdminService"/>).
	/// </summary>
	/// <param name="id">
	/// The row of the background.
	/// </param>
	/// <exception cref="NotFoundException">
	/// There is no common background with that id.
	/// </exception>
	public async Task DeleteCommonBackground(int id)
	{
		db.LibraryBackgrounds.Remove(await FindCommonBackground(id));
		await db.SaveChangesAsync();
	}

	/// <summary>
	/// The common background with an id.
	/// </summary>
	/// <exception cref="NotFoundException">
	/// There is no common background with that id.
	/// </exception>
	private async Task<LibraryBackground> FindCommonBackground(int id)
	{
		return await db.LibraryBackgrounds.SingleOrDefaultAsync(libraryBackground => libraryBackground.Id == id && libraryBackground.CreationId == null)
			?? throw new NotFoundException($"Common background {id} was not found.");
	}

	/// <summary>
	/// The backgrounds of a program file that have an id, by id: their name, their place in the list and their drawing as
	/// JSON. When two backgrounds share an id, the first one counts.
	/// </summary>
	/// <exception cref="BadRequestException">
	/// A background has an id, a name or a drawing that is not valid.
	/// </exception>
	private Dictionary<string, (string Name, int Position, string Drawing)> BackgroundsOf(JsonNode programFile)
	{
		var backgrounds = new Dictionary<string, (string Name, int Position, string Drawing)>();

		if (programFile["environment"]?["backgrounds"] is not JsonArray list)
		{
			return backgrounds;
		}

		for (var position = 0; position < list.Count; position++)
		{
			if (list[position] is not JsonObject background || background["id"] is null)
			{
				continue;
			}

			if (background["id"] is not JsonValue idValue || !idValue.TryGetValue<string>(out var backgroundId) || string.IsNullOrWhiteSpace(backgroundId) || backgroundId.Length > MaxBackgroundIdLength)
			{
				throw new BadRequestException($"El fondo {position + 1} del programa no tiene un id válido.");
			}

			if (backgrounds.ContainsKey(backgroundId))
			{
				continue;
			}

			var name = background["name"] is JsonValue nameValue && nameValue.TryGetValue<string>(out var text) ? text : "";
			name = CheckName(name);

			var drawing = DrawingOf(background);
			validator.Validate(drawing, $"El fondo \"{name}\"");
			backgrounds[backgroundId] = (name, position, drawing.ToJsonString());
		}

		return backgrounds;
	}

	/// <summary>
	/// The drawing of a background of an environment: its pictures, each one once with the faces that show it (the
	/// environment repeats it on every face), and its design when it has one.
	/// </summary>
	private static JsonObject DrawingOf(JsonObject background)
	{
		var pictures = (background["images"] as JsonObject ?? [])
			.GroupBy(image => image.Value!.ToJsonString())
			.Select(group => (JsonNode) new JsonObject
			{
				["faces"] = new JsonArray(group.Select(image => (JsonNode) JsonValue.Create(image.Key)).ToArray()),
				["pixels"] = JsonNode.Parse(group.Key),
			})
			.ToArray();

		var drawing = new JsonObject { ["pictures"] = new JsonArray(pictures) };

		if (background["design"] is { } design)
		{
			drawing["design"] = design.DeepClone();
		}

		return drawing;
	}

	/// <summary>
	/// The name of a background, trimmed.
	/// </summary>
	/// <exception cref="BadRequestException">
	/// The name is empty or too long.
	/// </exception>
	private static string CheckName(string name)
	{
		var trimmed = name.Trim();

		if (trimmed.Length == 0)
		{
			throw new BadRequestException("El fondo necesita un nombre.");
		}

		if (trimmed.Length > MaxNameLength)
		{
			throw new BadRequestException($"El nombre de un fondo puede tener hasta {MaxNameLength} caracteres.");
		}

		return trimmed;
	}

	/// <summary>
	/// A background as the endpoints return it.
	/// </summary>
	private static LibraryBackgroundResponse ToResponse(LibraryBackground libraryBackground)
	{
		return new LibraryBackgroundResponse(
			libraryBackground.Id,
			libraryBackground.BackgroundId,
			libraryBackground.Name,
			JsonNode.Parse(libraryBackground.Drawing) ?? new JsonObject(),
			libraryBackground.UpdatedAt
		);
	}
}
