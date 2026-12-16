using System.Reflection;
using System.Text.Json.Nodes;
using Json.Schema;
using kuv_api.Models.Exceptions;

namespace kuv_api.Services;

/// <summary>
/// Checks the drawing of something of the library against a schema of the <c>Schemas</c> folder, which is embedded in the
/// API. Each kind of drawing has its own validator, which only says its schema.
/// </summary>
/// <param name="schemaResource">
/// Name the schema is embedded with.
/// </param>
public abstract class DrawingValidator(string schemaResource)
{
	/// <summary>
	/// The schema every drawing must follow.
	/// </summary>
	private readonly JsonSchema schema = LoadSchema(schemaResource);

	/// <summary>
	/// Checks a drawing against the schema.
	/// </summary>
	/// <param name="drawing">
	/// The drawing.
	/// </param>
	/// <param name="what">
	/// What the drawing is, for the message (<c>El objeto "pelota"</c>).
	/// </param>
	/// <exception cref="BadRequestException">
	/// The drawing does not follow the schema. The message says where.
	/// </exception>
	public void Validate(JsonNode drawing, string what)
	{
		var results = schema.Evaluate(System.Text.Json.JsonSerializer.SerializeToElement(drawing), new EvaluationOptions { OutputFormat = OutputFormat.List });

		if (results.IsValid)
		{
			return;
		}

		// The deepest error is the most precise one; the ones above it only say that something below failed
		var problem = (results.Details ?? [])
			.Where(detail => detail.Errors is { Count: > 0 })
			.OrderByDescending(detail => detail.InstanceLocation.ToString().Length)
			.Select(detail => $"{detail.InstanceLocation}: {detail.Errors!.First().Value}")
			.FirstOrDefault();

		throw new BadRequestException($"{what} no tiene un dibujo válido. {problem}");
	}

	/// <summary>
	/// Reads an embedded schema.
	/// </summary>
	private static JsonSchema LoadSchema(string resource)
	{
		using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)
			?? throw new InvalidOperationException($"The schema {resource} is not embedded in the API.");
		using var reader = new StreamReader(stream);

		return JsonSchema.FromText(reader.ReadToEnd());
	}
}
