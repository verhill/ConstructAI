namespace ConstructAI.Api.Design.Models;

public record Generate3DModelRequest
{
    public string? HouseShapeKey { get; init; }
    public int? Floors { get; init; }
    public string? ShapeImageUrl { get; init; }
}
