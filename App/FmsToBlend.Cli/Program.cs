using System.Globalization;
using FmsToBlend.Core;

if (args.Length < 2)
{
    Console.WriteLine("Usage: FmsToBlend.Cli <input.fms> <output.glb|obj> [--downsample N] [--sea-level F] [--vertical-scale F] [--horizontal-scale F] [--smoothing F] [--river-depth F] [--beach-width F] [--detail F] [--no-rivers] [--no-water] [--flat-colors]");
    return 1;
}

string input = args[0];
string output = args[1];
string ext = Path.GetExtension(output).ToLowerInvariant();
if (ext is not (".glb" or ".obj"))
{
    Console.WriteLine($"Unsupported output extension: {ext}. Use .glb or .obj.");
    return 1;
}

ExportFormat format = ext == ".obj" ? ExportFormat.Obj : ExportFormat.Glb;

int downsample = 4;
float seaLevel = 17f;
float verticalScale = 10f;
float horizontalScale = 1f;
float smoothing = 6f;
float riverDepth = 1f;
float beachWidth = 40f;
float detail = 0f;
bool includeWater = true;
bool useRivers = true;
bool useBiomeColors = true;
bool seaLevelGiven = false;

for (int i = 2; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--downsample":
            downsample = int.Parse(args[++i], CultureInfo.InvariantCulture);
            break;
        case "--sea-level":
            seaLevel = float.Parse(args[++i], CultureInfo.InvariantCulture);
            seaLevelGiven = true;
            break;
        case "--vertical-scale":
            verticalScale = float.Parse(args[++i], CultureInfo.InvariantCulture);
            break;
        case "--horizontal-scale":
            horizontalScale = float.Parse(args[++i], CultureInfo.InvariantCulture);
            break;
        case "--smoothing":
            smoothing = float.Parse(args[++i], CultureInfo.InvariantCulture);
            break;
        case "--river-depth":
            riverDepth = float.Parse(args[++i], CultureInfo.InvariantCulture);
            break;
        case "--beach-width":
            beachWidth = float.Parse(args[++i], CultureInfo.InvariantCulture);
            break;
        case "--detail":
            detail = float.Parse(args[++i], CultureInfo.InvariantCulture);
            break;
        case "--no-rivers":
            useRivers = false;
            break;
        case "--no-water":
            includeWater = false;
            break;
        case "--flat-colors":
            useBiomeColors = false;
            break;
    }
}

FmsMap map = FmsFile.Load(input);
if (!seaLevelGiven)
{
    seaLevel = map.SeaLevelHint;
}

var options = new TerrainOptions
{
    Downsample = downsample,
    SeaLevel = seaLevel,
    VerticalScale = verticalScale,
    HorizontalScale = horizontalScale,
    Smoothing = smoothing,
    RiverDepth = riverDepth,
    BeachWidth = beachWidth,
    DetailNoise = detail,
    UseRivers = useRivers,
    UseBiomeColors = useBiomeColors,
    IncludeWater = includeWater
};

ExportResult result = Exporter.Export(map, options, output, format);
int riverCells = map.CellRiver?.Count(r => r > 0) ?? 0;
Console.WriteLine($"Source: {Path.GetFileName(input)} ({map.Width}x{map.Height}, cells={map.CellCount}, rivers={riverCells}, sea={seaLevel})");
Console.WriteLine($"Output: {result.Path} ({new FileInfo(result.Path).Length:N0} bytes)");
Console.WriteLine($"Vertices: {result.VertexCount:N0}, Triangles: {result.TriangleCount:N0}, Y: {result.MinY:F1}..{result.MaxY:F1}");
return 0;
