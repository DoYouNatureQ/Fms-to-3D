namespace FmsToBlend.Core;

public sealed class TerrainMesh
{
    private static readonly (float H, float R, float G, float B)[] ColorStops =
    [
        (-12f, 0.04f, 0.12f, 0.28f),
        (-4f, 0.10f, 0.28f, 0.48f),
        (0f, 0.16f, 0.40f, 0.60f),
        (2f, 0.76f, 0.72f, 0.54f),
        (6f, 0.52f, 0.60f, 0.34f),
        (14f, 0.32f, 0.52f, 0.27f),
        (28f, 0.48f, 0.50f, 0.30f),
        (44f, 0.45f, 0.40f, 0.35f),
        (62f, 0.88f, 0.89f, 0.92f)
    ];

    private static readonly (float R, float G, float B)[] BiomePalette =
    [
        (0.16f, 0.36f, 0.52f),
        (0.78f, 0.70f, 0.46f),
        (0.42f, 0.62f, 0.28f),
        (0.42f, 0.62f, 0.28f),
        (0.55f, 0.44f, 0.33f),
        (0.20f, 0.45f, 0.20f),
        (0.42f, 0.62f, 0.28f),
        (0.50f, 0.55f, 0.34f),
        (0.42f, 0.62f, 0.28f),
        (0.58f, 0.55f, 0.50f)
    ];

    public required float[] Positions { get; init; }
    public required float[] Normals { get; init; }
    public required float[] Colors { get; init; }
    public required uint[] Indices { get; init; }
    public required int GridWidth { get; init; }
    public required int GridHeight { get; init; }
    public required float[] WaterPositions { get; init; }
    public required uint[] WaterIndices { get; init; }
    public required float MinY { get; init; }
    public required float MaxY { get; init; }
    public required float Width { get; init; }
    public required float Depth { get; init; }

    public static TerrainMesh Build(FmsMap map, TerrainOptions options)
    {
        int step = Math.Clamp(options.Downsample, 1, 8);
        int gw = (int)Math.Ceiling((map.Width - 1) / (double)step) + 1;
        int gh = (int)Math.Ceiling((map.Height - 1) / (double)step) + 1;
        int count = gw * gh;
        float sea = options.SeaLevel;

        float[] field = SampleHeight(map, step, gw, gh);
        float smoothing = MathF.Max(0f, options.Smoothing);
        if (smoothing > 0f)
        {
            int radius = Math.Clamp((int)MathF.Round(smoothing), 1, 10);
            int passes = smoothing > 5f ? 2 : 1;
            float[] blurTemp = new float[count];
            for (int pass = 0; pass < passes; pass++)
            {
                BoxBlur(field, blurTemp, gw, gh, radius);
            }
        }

        float[]? riverW = BuildRiverWeights(map, options, step, gw, gh);
        if (riverW is not null)
        {
            float protect = 1f / MathF.Max(0.5f, 3.5f);
            for (int i = 0; i < count; i++)
            {
                float bank = Math.Clamp((field[i] - sea - 0.5f) * protect, 0f, 1f);
                field[i] -= options.RiverDepth * 3.2f * riverW[i] * bank;
            }
        }

        ApplyOceanShelf(map, field, step, gw, gh, sea);
        ApplyBeachRamp(map, field, step, gw, gh, sea, options.BeachWidth);

        if (options.DetailNoise > 0f)
        {
            AddDetailNoise(field, riverW, options, step, gw, gh, sea);
        }

        float[] positions = new float[count * 3];
        float[] normals = new float[count * 3];
        float[] colors = new float[count * 4];
        uint[] indices = new uint[(gw - 1) * (gh - 1) * 6];

        float halfW = (map.Width - 1) * 0.5f;
        float halfH = (map.Height - 1) * 0.5f;
        float minY = float.MaxValue;
        float maxY = float.MinValue;

        for (int gy = 0; gy < gh; gy++)
        {
            int py = Math.Min(gy * step, map.Height - 1);
            float z = (py - halfH) * options.HorizontalScale;

            for (int gx = 0; gx < gw; gx++)
            {
                int px = Math.Min(gx * step, map.Width - 1);
                int i = (gy * gw) + gx;
                float h = field[i];
                float y = (h - sea) * options.VerticalScale;
                float x = (px - halfW) * options.HorizontalScale;

                int vi = i * 3;
                positions[vi] = x;
                positions[vi + 1] = y;
                positions[vi + 2] = z;

                float slope = SlopeAt(field, gw, gh, gx, gy) / MathF.Max(1f, step);
                float w = riverW?[i] ?? 0f;
                (float r, float g, float b, float a) = options.UseBiomeColors
                    ? BiomeColorAt(map, py * map.Width + px, h, sea, slope, w)
                    : ColorAt(h - sea);
                int ci = i * 4;
                colors[ci] = r;
                colors[ci + 1] = g;
                colors[ci + 2] = b;
                colors[ci + 3] = a;

                if (y < minY)
                {
                    minY = y;
                }
                if (y > maxY)
                {
                    maxY = y;
                }
            }
        }

        int ii = 0;
        for (int gy = 0; gy < gh - 1; gy++)
        {
            for (int gx = 0; gx < gw - 1; gx++)
            {
                uint a = (uint)((gy * gw) + gx);
                uint b = a + 1;
                uint c = a + (uint)gw;
                uint d = c + 1;
                indices[ii++] = a;
                indices[ii++] = c;
                indices[ii++] = b;
                indices[ii++] = b;
                indices[ii++] = c;
                indices[ii++] = d;
            }
        }

        AccumulateNormals(positions, normals, indices);

        float waterHalfW = halfW * options.HorizontalScale;
        float waterHalfH = halfH * options.HorizontalScale;
        float[] waterPositions;
        uint[] waterIndices;

        if (options.IncludeWater)
        {
            waterPositions = new float[count * 3];
            for (int gy = 0; gy < gh; gy++)
            {
                int py = Math.Min(gy * step, map.Height - 1);
                float z = (py - halfH) * options.HorizontalScale;
                for (int gx = 0; gx < gw; gx++)
                {
                    int px = Math.Min(gx * step, map.Width - 1);
                    int wi = (gy * gw + gx) * 3;
                    waterPositions[wi] = (px - halfW) * options.HorizontalScale;
                    waterPositions[wi + 1] = 0f;
                    waterPositions[wi + 2] = z;
                }
            }

            var waterTris = new List<uint>((gw - 1) * (gh - 1) * 6 / 2);
            for (int gy = 0; gy < gh - 1; gy++)
            {
                for (int gx = 0; gx < gw - 1; gx++)
                {
                    int px = Math.Min((gx + 1) * step, map.Width - 1);
                    int py = Math.Min((gy + 1) * step, map.Height - 1);
                    if (map.BiomeBase[py * map.Width + px] != 0)
                    {
                        continue;
                    }

                    uint a = (uint)((gy * gw) + gx);
                    uint b = a + 1;
                    uint c = a + (uint)gw;
                    uint d = c + 1;
                    waterTris.Add(a);
                    waterTris.Add(c);
                    waterTris.Add(b);
                    waterTris.Add(b);
                    waterTris.Add(c);
                    waterTris.Add(d);
                }
            }

            waterIndices = [.. waterTris];
            if (waterIndices.Length == 0)
            {
                waterPositions = [];
            }
        }
        else
        {
            waterPositions = [];
            waterIndices = [];
        }

        return new TerrainMesh
        {
            Positions = positions,
            Normals = normals,
            Colors = colors,
            Indices = indices,
            GridWidth = gw,
            GridHeight = gh,
            WaterPositions = waterPositions,
            WaterIndices = waterIndices,
            MinY = minY,
            MaxY = maxY,
            Width = waterHalfW * 2f,
            Depth = waterHalfH * 2f
        };
    }

    private static void ApplyOceanShelf(FmsMap map, float[] field, int step, int gw, int gh, float sea)
    {
        int count = gw * gh;
        bool[] water = new bool[count];
        for (int gy = 0; gy < gh; gy++)
        {
            int py = Math.Min(gy * step, map.Height - 1);
            int row = py * map.Width;
            for (int gx = 0; gx < gw; gx++)
            {
                int px = Math.Min(gx * step, map.Width - 1);
                water[(gy * gw) + gx] = map.BiomeBase[row + px] == 0;
            }
        }

        float[] dist = new float[count];
        bool[] land = new bool[count];
        for (int i = 0; i < count; i++)
        {
            land[i] = !water[i];
        }
        DistanceTransform(land, gw, gh, dist);

        float shelf = MathF.Max(6f, 84f / step);
        for (int i = 0; i < count; i++)
        {
            if (!water[i])
            {
                continue;
            }

            float floorDepth = Math.Clamp(sea - field[i], 1.5f, 12f);
            float t = Math.Clamp(dist[i] / shelf, 0f, 1f);
            t *= t * (3f - (2f * t));
            field[i] = sea - 0.3f - (floorDepth * t);
        }
    }

    private static void ApplyBeachRamp(FmsMap map, float[] field, int step, int gw, int gh, float sea, float beachPixels)
    {
        if (beachPixels <= 0f)
        {
            return;
        }

        int count = gw * gh;
        bool[] water = new bool[count];
        for (int gy = 0; gy < gh; gy++)
        {
            int py = Math.Min(gy * step, map.Height - 1);
            int row = py * map.Width;
            for (int gx = 0; gx < gw; gx++)
            {
                int px = Math.Min(gx * step, map.Width - 1);
                water[(gy * gw) + gx] = map.BiomeBase[row + px] == 0;
            }
        }

        float[] dist = new float[count];
        DistanceTransform(water, gw, gh, dist);

        float beach = MathF.Max(1f, beachPixels / step);
        for (int i = 0; i < count; i++)
        {
            if (water[i])
            {
                continue;
            }

            float t = Math.Clamp(dist[i] / beach, 0f, 1f);
            t *= t * (3f - (2f * t));
            field[i] = sea + 0.3f + ((field[i] - sea - 0.3f) * t);
        }
    }

    private static void DistanceTransform(bool[] zero, int gw, int gh, float[] dist)
    {
        for (int i = 0; i < dist.Length; i++)
        {
            dist[i] = zero[i] ? 0f : float.MaxValue;
        }

        for (int gy = 0; gy < gh; gy++)
        {
            for (int gx = 0; gx < gw; gx++)
            {
                int i = (gy * gw) + gx;
                if (zero[i])
                {
                    continue;
                }

                float d = dist[i];
                if (gy > 0)
                {
                    d = MathF.Min(d, dist[i - gw] + 1f);
                    if (gx > 0)
                    {
                        d = MathF.Min(d, dist[i - gw - 1] + 1.414f);
                    }
                    if (gx + 1 < gw)
                    {
                        d = MathF.Min(d, dist[i - gw + 1] + 1.414f);
                    }
                }
                if (gx > 0)
                {
                    d = MathF.Min(d, dist[i - 1] + 1f);
                }
                dist[i] = d;
            }
        }

        for (int gy = gh - 1; gy >= 0; gy--)
        {
            for (int gx = gw - 1; gx >= 0; gx--)
            {
                int i = (gy * gw) + gx;
                if (zero[i])
                {
                    continue;
                }

                float d = dist[i];
                if (gy + 1 < gh)
                {
                    d = MathF.Min(d, dist[i + gw] + 1f);
                    if (gx + 1 < gw)
                    {
                        d = MathF.Min(d, dist[i + gw + 1] + 1.414f);
                    }
                    if (gx > 0)
                    {
                        d = MathF.Min(d, dist[i + gw - 1] + 1.414f);
                    }
                }
                if (gx + 1 < gw)
                {
                    d = MathF.Min(d, dist[i + 1] + 1f);
                }
                dist[i] = d;
            }
        }
    }

    private static float[] SampleHeight(FmsMap map, int step, int gw, int gh)
    {
        float[] field = new float[gw * gh];
        byte[] src = map.HeightData;

        for (int gy = 0; gy < gh; gy++)
        {
            int y0 = Math.Min(gy * step, map.Height - 1);
            int y1 = Math.Min(y0 + step, map.Height);

            for (int gx = 0; gx < gw; gx++)
            {
                int x0 = Math.Min(gx * step, map.Width - 1);
                int x1 = Math.Min(x0 + step, map.Width);
                int i = (gy * gw) + gx;

                if (step == 1)
                {
                    field[i] = src[(y0 * map.Width) + x0];
                    continue;
                }

                double sum = 0;
                for (int y = y0; y < y1; y++)
                {
                    int row = y * map.Width;
                    for (int x = x0; x < x1; x++)
                    {
                        sum += src[row + x];
                    }
                }
                field[i] = (float)(sum / ((y1 - y0) * (x1 - x0)));
            }
        }
        return field;
    }

    private static float[]? BuildRiverWeights(FmsMap map, TerrainOptions options, int step, int gw, int gh)
    {
        if (!options.UseRivers || map.CellIdMap is null || map.CellFlux is null || map.CellCount <= 0)
        {
            return null;
        }

        int[] idMap = map.CellIdMap;
        float[] flux = map.CellFlux;
        ushort[]? riverIds = map.CellRiver;
        float fluxMax = 1f;
        for (int c = 0; c < map.CellCount; c++)
        {
            if (flux[c] > fluxMax)
            {
                fluxMax = flux[c];
            }
        }

        float logMax = MathF.Log10(1f + fluxMax);
        float[] w = new float[gw * gh];
        byte[] height = map.HeightData;
        byte[] baseId = map.BiomeBase;
        int W = map.Width;
        int H = map.Height;

        for (int gy = 0; gy < gh; gy++)
        {
            int y0 = Math.Min(gy * step, H - 1);
            int y1 = Math.Min(y0 + step, H);
            for (int gx = 0; gx < gw; gx++)
            {
                int x0 = Math.Min(gx * step, W - 1);
                int x1 = Math.Min(x0 + step, W);
                float best = 0f;

                for (int y = y0; y < y1; y++)
                {
                    int row = y * W;
                    for (int x = x0; x < x1; x++)
                    {
                        int p = row + x;
                        if (baseId[p] == 0 || height[p] <= 0)
                        {
                            continue;
                        }

                        int c = idMap[p];
                        if (c < 0 || c >= map.CellCount)
                        {
                            continue;
                        }

                        float f = flux[c];
                        float v = f > 1f ? MathF.Log10(1f + f) / logMax : 0f;
                        if (riverIds is not null && riverIds[c] > 0 && v < 0.5f)
                        {
                            v = 0.5f;
                        }
                        if (v > best)
                        {
                            best = v;
                        }
                    }
                }

                w[(gy * gw) + gx] = best;
            }
        }

        float[] temp = new float[gw * gh];
        BoxBlur(w, temp, gw, gh, 1);
        return w;
    }

    private static void AddDetailNoise(float[] field, float[]? riverW, TerrainOptions options, int step, int gw, int gh, float sea)
    {
        for (int gy = 0; gy < gh; gy++)
        {
            for (int gx = 0; gx < gw; gx++)
            {
                int i = (gy * gw) + gx;
                float h = field[i];
                float mask = Math.Clamp((h - sea) / 28f, 0f, 1f);
                if (mask <= 0f)
                {
                    continue;
                }

                if (riverW is not null)
                {
                    mask *= 1f - Math.Clamp(riverW[i] * 1.6f, 0f, 1f);
                    if (mask <= 0f)
                    {
                        continue;
                    }
                }

                float nx = gx * step / 19f;
                float ny = gy * step / 19f;
                float n = Fbm(nx, ny);
                field[i] = h + options.DetailNoise * n * mask;
            }
        }
    }

    private static float Fbm(float x, float y)
    {
        float sum = 0f;
        float amp = 0.5f;
        float norm = 0f;
        for (int o = 0; o < 4; o++)
        {
            sum += amp * ValueNoise(x, y, o);
            norm += amp;
            x = (x * 2f) + 11.3f;
            y = (y * 2f) + 7.9f;
            amp *= 0.5f;
        }
        return sum / norm - 0.5f;
    }

    private static float ValueNoise(float x, float y, int octave)
    {
        int seed = (int)((uint)octave * 0x9E3779B1u);
        int xi = (int)MathF.Floor(x);
        int yi = (int)MathF.Floor(y);
        float tx = x - xi;
        float ty = y - yi;
        tx = tx * tx * (3f - (2f * tx));
        ty = ty * ty * (3f - (2f * ty));

        float a = Hash01(xi, yi, seed);
        float b = Hash01(xi + 1, yi, seed);
        float c = Hash01(xi, yi + 1, seed);
        float d = Hash01(xi + 1, yi + 1, seed);
        return a + ((b - a) * tx) + ((c - a) * ty) + ((a - b - c + d) * tx * ty);
    }

    private static float Hash01(int x, int y, int seed)
    {
        uint h = (uint)(x * 374761393) ^ (uint)(y * 668265263) ^ (uint)seed;
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0xFFFF) / 65535f;
    }

    private static float SlopeAt(float[] field, int w, int h, int x, int y)
    {
        int i = (y * w) + x;
        float xl = x > 0 ? field[i - 1] : field[i];
        float xr = x + 1 < w ? field[i + 1] : field[i];
        float yu = y > 0 ? field[i - w] : field[i];
        float yd = y + 1 < h ? field[i + w] : field[i];
        float dx = (xr - xl) * 0.5f;
        float dy = (yd - yu) * 0.5f;
        return MathF.Sqrt((dx * dx) + (dy * dy));
    }

    private static (float, float, float, float) BiomeColorAt(FmsMap map, int pixel, float h, float sea, float slope, float riverW)
    {
        float r, g, b;

        if (map.BiomeBase[pixel] == 0 || h < sea)
        {
            float t = Math.Clamp((sea - h) / 26f, 0f, 1f);
            r = 0.22f + ((0.02f - 0.22f) * t);
            g = 0.44f + ((0.08f - 0.44f) * t);
            b = 0.60f + ((0.20f - 0.60f) * t);
            return (r, g, b, 1f);
        }

        int id = map.BiomeId[pixel];
        var baseColor = id < BiomePalette.Length ? BiomePalette[id] : (R: 0.42f, G: 0.62f, B: 0.28f);
        r = baseColor.R;
        g = baseColor.G;
        b = baseColor.B;

        float tRock = Math.Clamp((h - sea - 20f) / 35f, 0f, 1f) * 0.5f;
        r += (0.55f - r) * tRock;
        g += (0.52f - g) * tRock;
        b += (0.47f - b) * tRock;

        float tSnow = Math.Clamp((h - sea - 45f) / 10f, 0f, 1f);
        r += (0.93f - r) * tSnow;
        g += (0.94f - g) * tSnow;
        b += (0.96f - b) * tSnow;

        if (riverW > 0f)
        {
            float tR = Math.Clamp(riverW * 1.3f, 0f, 1f);
            r += (0.13f - r) * tR;
            g += (0.30f - g) * tR;
            b += (0.42f - b) * tR;
        }

        float shade = 1f - Math.Clamp(slope * 0.55f, 0f, 0.3f);
        return (r * shade, g * shade, b * shade, 1f);
    }

    private static void BoxBlur(float[] field, float[] temp, int w, int h, int r)
    {
        int win = (2 * r) + 1;

        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            float sum = 0;
            for (int k = -r; k <= r; k++)
            {
                sum += field[row + Math.Clamp(k, 0, w - 1)];
            }
            for (int x = 0; x < w; x++)
            {
                temp[row + x] = sum / win;
                int remove = Math.Clamp(x - r, 0, w - 1);
                int add = Math.Clamp(x + r + 1, 0, w - 1);
                sum += field[row + add] - field[row + remove];
            }
        }

        for (int x = 0; x < w; x++)
        {
            float sum = 0;
            for (int k = -r; k <= r; k++)
            {
                sum += temp[(Math.Clamp(k, 0, h - 1) * w) + x];
            }
            for (int y = 0; y < h; y++)
            {
                field[(y * w) + x] = sum / win;
                int remove = Math.Clamp(y - r, 0, h - 1);
                int add = Math.Clamp(y + r + 1, 0, h - 1);
                sum += temp[(add * w) + x] - temp[(remove * w) + x];
            }
        }
    }

    private static void AccumulateNormals(float[] positions, float[] normals, uint[] indices)
    {
        for (int i = 0; i < indices.Length; i += 3)
        {
            int i0 = (int)indices[i] * 3;
            int i1 = (int)indices[i + 1] * 3;
            int i2 = (int)indices[i + 2] * 3;

            float ax = positions[i1] - positions[i0];
            float ay = positions[i1 + 1] - positions[i0 + 1];
            float az = positions[i1 + 2] - positions[i0 + 2];
            float bx = positions[i2] - positions[i0];
            float by = positions[i2 + 1] - positions[i0 + 1];
            float bz = positions[i2 + 2] - positions[i0 + 2];

            float nx = (ay * bz) - (az * by);
            float ny = (az * bx) - (ax * bz);
            float nz = (ax * by) - (ay * bx);

            normals[i0] += nx;
            normals[i0 + 1] += ny;
            normals[i0 + 2] += nz;
            normals[i1] += nx;
            normals[i1 + 1] += ny;
            normals[i1 + 2] += nz;
            normals[i2] += nx;
            normals[i2 + 1] += ny;
            normals[i2 + 2] += nz;
        }

        for (int i = 0; i < normals.Length; i += 3)
        {
            float x = normals[i];
            float y = normals[i + 1];
            float z = normals[i + 2];
            float len = MathF.Sqrt((x * x) + (y * y) + (z * z));
            if (len > 1e-6f)
            {
                normals[i] = x / len;
                normals[i + 1] = y / len;
                normals[i + 2] = z / len;
            }
            else
            {
                normals[i] = 0f;
                normals[i + 1] = 1f;
                normals[i + 2] = 0f;
            }
        }
    }

    private static (float, float, float, float) ColorAt(float delta)
    {
        if (delta <= ColorStops[0].H)
        {
            var first = ColorStops[0];
            return (first.R, first.G, first.B, 1f);
        }

        for (int i = 1; i < ColorStops.Length; i++)
        {
            if (delta >= ColorStops[i].H)
            {
                continue;
            }
            var a = ColorStops[i - 1];
            var b = ColorStops[i];
            float t = (delta - a.H) / (b.H - a.H);
            return (
                a.R + ((b.R - a.R) * t),
                a.G + ((b.G - a.G) * t),
                a.B + ((b.B - a.B) * t),
                1f);
        }

        var last = ColorStops[^1];
        return (last.R, last.G, last.B, 1f);
    }
}
