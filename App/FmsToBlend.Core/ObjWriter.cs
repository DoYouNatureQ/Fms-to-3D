using System.Globalization;
using System.Text;

namespace FmsToBlend.Core;

public static class ObjWriter
{
    public static void Write(string path, TerrainMesh mesh, bool includeWater)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20);
        using var sw = new StreamWriter(fs, new UTF8Encoding(false));
        sw.WriteLine("o FmsTerrain");

        sw.WriteLine("g Terrain");
        for (int i = 0; i < mesh.Positions.Length; i += 3)
        {
            sw.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"v {mesh.Positions[i]:R} {mesh.Positions[i + 1]:R} {mesh.Positions[i + 2]:R}"));
        }
        for (int i = 0; i < mesh.Normals.Length; i += 3)
        {
            sw.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"vn {mesh.Normals[i]:R} {mesh.Normals[i + 1]:R} {mesh.Normals[i + 2]:R}"));
        }
        for (int i = 0; i < mesh.Indices.Length; i += 3)
        {
            uint a = mesh.Indices[i] + 1;
            uint b = mesh.Indices[i + 1] + 1;
            uint c = mesh.Indices[i + 2] + 1;
            sw.WriteLine($"f {a}//{a} {b}//{b} {c}//{c}");
        }

        if (includeWater && mesh.WaterPositions.Length > 0)
        {
            uint baseVertex = (uint)(mesh.Positions.Length / 3);
            uint baseNormal = (uint)(mesh.Normals.Length / 3) + 1;
            sw.WriteLine("g Water");
            sw.WriteLine("vn 0 1 0");
            for (int i = 0; i < mesh.WaterPositions.Length; i += 3)
            {
                sw.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"v {mesh.WaterPositions[i]:R} {mesh.WaterPositions[i + 1]:R} {mesh.WaterPositions[i + 2]:R}"));
            }
            for (int i = 0; i < mesh.WaterIndices.Length; i += 3)
            {
                uint a = baseVertex + mesh.WaterIndices[i] + 1;
                uint b = baseVertex + mesh.WaterIndices[i + 1] + 1;
                uint c = baseVertex + mesh.WaterIndices[i + 2] + 1;
                sw.WriteLine($"f {a}//{baseNormal} {b}//{baseNormal} {c}//{baseNormal}");
            }
        }
    }
}
