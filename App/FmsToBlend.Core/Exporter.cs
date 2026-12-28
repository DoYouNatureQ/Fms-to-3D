namespace FmsToBlend.Core;

public enum ExportFormat
{
    Glb,
    Obj,
    Blend
}

public sealed record ExportResult(
    string Path,
    ExportFormat Format,
    int VertexCount,
    int TriangleCount,
    float MinY,
    float MaxY,
    bool BlenderConversionPending);

public static class Exporter
{
    public static ExportResult Export(FmsMap map, TerrainOptions options, string outputPath, ExportFormat format)
    {
        TerrainMesh mesh = TerrainMesh.Build(map, options);
        string dir = Path.GetDirectoryName(outputPath) ?? Directory.GetCurrentDirectory();
        Directory.CreateDirectory(dir);

        string target = format == ExportFormat.Blend
            ? Path.Combine(Path.GetTempPath(), $"fms2blend_{Guid.NewGuid():N}.glb")
            : outputPath;

        if (format == ExportFormat.Obj)
        {
            ObjWriter.Write(target, mesh, options.IncludeWater);
        }
        else
        {
            GlbWriter.Write(target, mesh, options.IncludeWater);
        }

        return new ExportResult(
            target,
            format,
            mesh.Positions.Length / 3,
            mesh.Indices.Length / 3,
            mesh.MinY,
            mesh.MaxY,
            format == ExportFormat.Blend);
    }
}
