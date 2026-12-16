namespace kuv_api.Services;

/// <summary>
/// Checks the drawing of an object of the library (its color, pixels and costumes) against
/// <c>Schemas/object-drawing.schema.json</c>.
/// </summary>
public sealed class ObjectDrawingValidator() : DrawingValidator("object-drawing.schema.json");
