namespace FmsToBlend.Core;

public sealed record TerrainOptions
{
    public int Downsample { get; init; } = 4;
    public float SeaLevel { get; init; } = 17f;
    public float VerticalScale { get; init; } = 10f;
    public float HorizontalScale { get; init; } = 1f;
    public float Smoothing { get; init; } = 6f;
    public bool IncludeWater { get; init; } = true;
    public bool UseRivers { get; init; } = true;
    public float RiverDepth { get; init; } = 1f;
    public float BeachWidth { get; init; } = 40f;
    public float DetailNoise { get; init; } = 0f;
    public bool UseBiomeColors { get; init; } = true;
}
