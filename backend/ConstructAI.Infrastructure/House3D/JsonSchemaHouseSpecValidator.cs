using ConstructAI.Application.House3D.Interfaces;
using NJsonSchema;

namespace ConstructAI.Infrastructure.House3D;

public sealed class JsonSchemaHouseSpecValidator : IHouseSpecValidator
{
    private readonly JsonSchema _schema;

    public JsonSchemaHouseSpecValidator(string schemaJson)
    {
        _schema = JsonSchema.FromJsonAsync(schemaJson).GetAwaiter().GetResult();
    }

    public HouseSpecValidationResult Validate(string json)
    {
        var errors = _schema.Validate(json);
        if (!errors.Any()) return HouseSpecValidationResult.Ok();

        var messages = errors
            .Select(e => string.IsNullOrEmpty(e.Path) ? e.Kind.ToString() : $"{e.Path}: {e.Kind}")
            .ToList();
        return HouseSpecValidationResult.Fail(messages);
    }
}
