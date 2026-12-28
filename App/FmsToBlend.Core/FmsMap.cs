namespace FmsToBlend.Core;

public sealed class FmsMap
{
    public required int FormatVersion { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required int CellCount { get; init; }
    public required byte[] HeightData { get; init; }
    public required byte[] BiomeBase { get; init; }
    public required byte[] BiomeId { get; init; }
    public required IReadOnlyList<string> SectionNames { get; init; }
    public required int SeaLevelHint { get; init; }
    public int[]? CellIdMap { get; init; }
    public float[]? CellFlux { get; init; }
    public ushort[]? CellRiver { get; init; }
}
