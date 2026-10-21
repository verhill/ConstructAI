namespace ConstructAI.Api.Design.Models;

public record GenerateConceptImageRequest(
    string UserPrompt,
    string? Preset,
    string? Size,
    /// <summary>
    /// Optional house footprint key: "rectangle", "square", "lshape" or "ushape".
    /// The backend resolves this to the corresponding Cloudinary image URL and
    /// forwards it to gpt-image-1 as a visual footprint reference.
    /// </summary>
    string? HouseShape,
    /// <summary>
    /// Optional explicit house footprint key. Preferred over HouseShape.
    /// </summary>
    string? HouseShapeKey,
    /// <summary>
    /// Optional explicit Cloudinary (or other allowed https) shape image URL.
    /// Sent as actual image input to the image edit endpoint.
    /// </summary>
    string? ShapeImageUrl
);
