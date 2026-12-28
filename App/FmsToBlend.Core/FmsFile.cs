using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;

namespace FmsToBlend.Core;

public static class FmsFile
{
    public static FmsMap Load(string path)
    {
        byte[] raw;
        using (FileStream fs = File.OpenRead(path))
        using (GZipStream gzip = new(fs, CompressionMode.Decompress))
        using (MemoryStream ms = new())
        {
            gzip.CopyTo(ms);
            raw = ms.ToArray();
        }

        return Parse(raw);
    }

    public static FmsMap Parse(byte[] raw)
    {
        if (raw.Length < 8 || raw[0] != 'F' || raw[1] != 'M' || raw[2] != 'S' || raw[3] != '1')
        {
            throw new InvalidDataException("Unsupported file: expected FMS1 container.");
        }

        int headerLength = BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(4, 4));
        if (headerLength <= 0 || headerLength > raw.Length - 8)
        {
            throw new InvalidDataException("Invalid FMS1 header length.");
        }

        using JsonDocument doc = JsonDocument.Parse(raw.AsMemory(8, headerLength));
        JsonElement root = doc.RootElement;
        JsonElement mapMeta = root.GetProperty("meta").GetProperty("map");

        int width = mapMeta.GetProperty("width").GetInt32();
        int height = mapMeta.GetProperty("height").GetInt32();
        int cellCount = mapMeta.TryGetProperty("cellCount", out JsonElement cc) ? cc.GetInt32() : 0;
        int version = root.GetProperty("formatVersion").GetInt32();

        ReadOnlySpan<byte> payload = raw.AsSpan(8 + headerLength);
        var names = new List<string>();
        byte[]? pixHeight = null;
        byte[]? pixBiomeBase = null;
        byte[]? pixBiomeId = null;
        byte[]? cellIdMapRaw = null;
        byte[]? cellFluxRaw = null;
        byte[]? cellRiverRaw = null;

        foreach (JsonElement section in root.GetProperty("sections").EnumerateArray())
        {
            string name = section.GetProperty("name").GetString() ?? string.Empty;
            names.Add(name);
            int offset = section.GetProperty("byteOffset").GetInt32();
            int length = section.GetProperty("byteLength").GetInt32();

            if (offset < 0 || length < 0 || offset + length > payload.Length)
            {
                throw new InvalidDataException($"Invalid section range: {name}");
            }

            switch (name)
            {
                case "pixHeight":
                    pixHeight = payload.Slice(offset, length).ToArray();
                    break;
                case "pixBiomeBase":
                    pixBiomeBase = payload.Slice(offset, length).ToArray();
                    break;
                case "pixBiomeId":
                    pixBiomeId = payload.Slice(offset, length).ToArray();
                    break;
                case "cellIdMap" when cellCount > 0 && length == width * height * 4:
                    cellIdMapRaw = payload.Slice(offset, length).ToArray();
                    break;
                case "cellFlux" when cellCount > 0 && length == cellCount * 4:
                    cellFluxRaw = payload.Slice(offset, length).ToArray();
                    break;
                case "cellRiver" when cellCount > 0 && length == cellCount * 2:
                    cellRiverRaw = payload.Slice(offset, length).ToArray();
                    break;
            }
        }

        int expected = width * height;
        if (pixHeight is null || pixHeight.Length != expected)
        {
            throw new InvalidDataException("Missing or mismatched pixHeight section.");
        }

        pixBiomeBase ??= new byte[expected];
        pixBiomeId ??= new byte[expected];
        if (pixBiomeBase.Length != expected || pixBiomeId.Length != expected)
        {
            throw new InvalidDataException("Mismatched biome section length.");
        }

        int[]? cellIdMap = null;
        float[]? cellFlux = null;
        ushort[]? cellRiver = null;

        if (cellIdMapRaw is not null)
        {
            cellIdMap = new int[expected];
            for (int i = 0; i < expected; i++)
            {
                cellIdMap[i] = BitConverter.ToInt32(cellIdMapRaw, i * 4);
            }
        }

        if (cellFluxRaw is not null && cellCount > 0)
        {
            cellFlux = new float[cellCount];
            for (int i = 0; i < cellCount; i++)
            {
                cellFlux[i] = BitConverter.ToSingle(cellFluxRaw, i * 4);
            }
        }

        if (cellRiverRaw is not null && cellCount > 0)
        {
            cellRiver = new ushort[cellCount];
            for (int i = 0; i < cellCount; i++)
            {
                cellRiver[i] = (ushort)(cellRiverRaw[i * 2] | (cellRiverRaw[i * 2 + 1] << 8));
            }
        }

        return new FmsMap
        {
            FormatVersion = version,
            Width = width,
            Height = height,
            CellCount = cellCount,
            HeightData = pixHeight,
            BiomeBase = pixBiomeBase,
            BiomeId = pixBiomeId,
            SectionNames = names,
            SeaLevelHint = EstimateSeaLevel(pixHeight, pixBiomeBase),
            CellIdMap = cellIdMap,
            CellFlux = cellFlux,
            CellRiver = cellRiver
        };
    }

    private static int EstimateSeaLevel(byte[] height, byte[] biomeBase)
    {
        int maxSea = -1;
        int minLand = 256;

        for (int i = 0; i < height.Length; i++)
        {
            if (biomeBase[i] == 0)
            {
                if (height[i] > maxSea)
                {
                    maxSea = height[i];
                }
            }
            else if (height[i] < minLand)
            {
                minLand = height[i];
            }
        }

        if (maxSea < 0 || minLand > 255 || maxSea >= minLand)
        {
            return 15;
        }

        return (maxSea + minLand) / 2;
    }
}
