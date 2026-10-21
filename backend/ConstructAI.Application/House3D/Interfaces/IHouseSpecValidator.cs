namespace ConstructAI.Application.House3D.Interfaces;

public sealed record HouseSpecValidationResult(bool IsValid, IReadOnlyList<string> Errors)
{
    public static HouseSpecValidationResult Ok()   => new(true,  Array.Empty<string>());
    public static HouseSpecValidationResult Fail(IReadOnlyList<string> errors) => new(false, errors);
}

public interface IHouseSpecValidator
{
    HouseSpecValidationResult Validate(string json);
}
