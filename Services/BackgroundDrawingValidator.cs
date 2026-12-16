namespace kuv_api.Services;

/// <summary>
/// Checks the drawing of a background of the library (its pictures and how they were made) against
/// <c>Schemas/background-drawing.schema.json</c>.
/// </summary>
public sealed class BackgroundDrawingValidator() : DrawingValidator("background-drawing.schema.json");
