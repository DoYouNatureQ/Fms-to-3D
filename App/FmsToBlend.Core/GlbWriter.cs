using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace FmsToBlend.Core;

public static class GlbWriter
{
    public static void Write(string path, TerrainMesh mesh, bool includeWater)
    {
        using var bin = new MemoryStream();
        var views = new List<object>();
        var accessors = new List<object>();

        int posView = AddView(bin, views, mesh.Positions, 34962);
        int normView = AddView(bin, views, mesh.Normals, 34962);
        int colorView = AddView(bin, views, mesh.Colors, 34962);
        int idxView = AddView(bin, views, mesh.Indices, 34963);

        int vertexCount = mesh.Positions.Length / 3;
        int posAccessor = AddAccessor(accessors, posView, 5126, "VEC3", vertexCount, Min(mesh.Positions, 3), Max(mesh.Positions, 3));
        int normAccessor = AddAccessor(accessors, normView, 5126, "VEC3", vertexCount);
        int colorAccessor = AddAccessor(accessors, colorView, 5126, "VEC4", vertexCount);
        int idxAccessor = AddAccessor(accessors, idxView, 5125, "SCALAR", mesh.Indices.Length);

        var primitives = new List<object>
        {
            new
            {
                attributes = new { POSITION = posAccessor, NORMAL = normAccessor, COLOR_0 = colorAccessor },
                indices = idxAccessor,
                material = 0,
                mode = 4
            }
        };

        if (includeWater && mesh.WaterPositions.Length > 0)
        {
            int wPosView = AddView(bin, views, mesh.WaterPositions, 34962);
            int wIdxView = AddView(bin, views, mesh.WaterIndices, 34963);
            int wVertexCount = mesh.WaterPositions.Length / 3;

            int wPosAccessor = AddAccessor(accessors, wPosView, 5126, "VEC3", wVertexCount, Min(mesh.WaterPositions, 3), Max(mesh.WaterPositions, 3));
            int wIdxAccessor = AddAccessor(accessors, wIdxView, 5125, "SCALAR", mesh.WaterIndices.Length);

            primitives.Add(new
            {
                attributes = new { POSITION = wPosAccessor },
                indices = wIdxAccessor,
                material = 1,
                mode = 4
            });
        }

        var gltf = new
        {
            asset = new { version = "2.0", generator = "FmsToBlend" },
            scene = 0,
            scenes = new[] { new { nodes = new[] { 0 } } },
            nodes = new[] { new { mesh = 0, name = "FmsTerrain" } },
            meshes = new[] { new { name = "FmsTerrain", primitives } },
            materials = new object[]
            {
                new
                {
                    name = "Terrain",
                    pbrMetallicRoughness = new
                    {
                        baseColorFactor = new[] { 1f, 1f, 1f, 1f },
                        metallicFactor = 0f,
                        roughnessFactor = 0.92f
                    },
                    doubleSided = true
                },
                new
                {
                    name = "Water",
                    pbrMetallicRoughness = new
                    {
                        baseColorFactor = new[] { 0.10f, 0.32f, 0.55f, 0.85f },
                        metallicFactor = 0.05f,
                        roughnessFactor = 0.18f
                    },
                    alphaMode = "BLEND",
                    doubleSided = true
                }
            },
            buffers = new[] { new { byteLength = (int)bin.Length } },
            bufferViews = views,
            accessors
        };

        byte[] json = JsonSerializer.SerializeToUtf8Bytes(gltf);
        int jsonPad = (4 - (json.Length % 4)) % 4;
        int binPad = (4 - ((int)bin.Length % 4)) % 4;
        int total = 12 + 8 + json.Length + jsonPad + 8 + (int)bin.Length + binPad;

        using var fs = File.Create(path);
        Span<byte> header = stackalloc byte[12];
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(0, 4), 0x46546C67u);
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(4, 4), 2u);
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(8, 4), (uint)total);
        fs.Write(header);

        Span<byte> jsonHeader = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(jsonHeader.Slice(0, 4), (uint)(json.Length + jsonPad));
        BinaryPrimitives.WriteUInt32LittleEndian(jsonHeader.Slice(4, 4), 0x4E4F534Au);
        fs.Write(jsonHeader);
        fs.Write(json);
        if (jsonPad > 0)
        {
            fs.Write(Encoding.ASCII.GetBytes(new string(' ', jsonPad)));
        }

        Span<byte> binHeader = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(binHeader.Slice(0, 4), (uint)(bin.Length + binPad));
        BinaryPrimitives.WriteUInt32LittleEndian(binHeader.Slice(4, 4), 0x004E4942u);
        fs.Write(binHeader);
        fs.Write(bin.ToArray());
        if (binPad > 0)
        {
            fs.Write(new byte[binPad]);
        }
    }

    private static int AddView(MemoryStream bin, List<object> views, float[] data, int target)
    {
        int offset = (int)bin.Length;
        byte[] bytes = new byte[data.Length * 4];
        Buffer.BlockCopy(data, 0, bytes, 0, bytes.Length);
        bin.Write(bytes, 0, bytes.Length);
        views.Add(new { buffer = 0, byteOffset = offset, byteLength = bytes.Length, target });
        return views.Count - 1;
    }

    private static int AddView(MemoryStream bin, List<object> views, uint[] data, int target)
    {
        int offset = (int)bin.Length;
        byte[] bytes = new byte[data.Length * 4];
        Buffer.BlockCopy(data, 0, bytes, 0, bytes.Length);
        bin.Write(bytes, 0, bytes.Length);
        views.Add(new { buffer = 0, byteOffset = offset, byteLength = bytes.Length, target });
        return views.Count - 1;
    }

    private static int AddAccessor(List<object> accessors, int bufferView, int componentType, string type, int count, float[]? min = null, float[]? max = null)
    {
        if (min is null || max is null)
        {
            accessors.Add(new { bufferView, componentType, count, type });
        }
        else
        {
            accessors.Add(new { bufferView, componentType, count, type, min, max });
        }
        return accessors.Count - 1;
    }

    private static float[] Min(float[] data, int stride)
    {
        float[] result = new float[stride];
        for (int i = 0; i < stride; i++)
        {
            result[i] = float.MaxValue;
        }
        for (int i = 0; i < data.Length; i += stride)
        {
            for (int c = 0; c < stride; c++)
            {
                if (data[i + c] < result[c])
                {
                    result[c] = data[i + c];
                }
            }
        }
        return result;
    }

    private static float[] Max(float[] data, int stride)
    {
        float[] result = new float[stride];
        for (int i = 0; i < stride; i++)
        {
            result[i] = float.MinValue;
        }
        for (int i = 0; i < data.Length; i += stride)
        {
            for (int c = 0; c < stride; c++)
            {
                if (data[i + c] > result[c])
                {
                    result[c] = data[i + c];
                }
            }
        }
        return result;
    }
}
