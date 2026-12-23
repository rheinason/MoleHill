using System.Drawing.Imaging;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using MoleHill.Core.Imagery;
using MoleHill.Rhino.Model;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;

#pragma warning disable CA1416

namespace MoleHill.Rhino.Services;

/// <summary>One composed surface-image texture: the JPEG on disk and the plan grid its pixels cover.</summary>
internal sealed record SurfaceImageTexture(string TexturePath, SurfaceImageLayout Layout, int ImageCount);

/// <summary>
/// Drapes the terrain's <see cref="TerrainDefinition.SurfaceImage"/> (picture frames, or any planar
/// surface carrying a bitmap texture) over its mesh: an appearance, like the terrain colour, never a build
/// input. Changing the images or moving a frame redraws the terrain; it never rebuilds it.
///
/// The images are composed off the UI thread into one texture covering the whole terrain (see
/// <see cref="SurfaceImageMosaic"/>), coarsest first so a sharper photo patches the one under it. The
/// result is a JPEG in a per-user cache, named by a hash of everything it depends on (source files and
/// their dates, frames, terrain extent, fill colour). Reopening a document therefore finds its texture
/// without decoding anything, and a stale texture keeps drawing until its replacement is ready.
/// </summary>
internal static class SurfaceImageService
{
    private const int CacheRetentionDays = 30;

    private static readonly object Gate = new();
    private static readonly Dictionary<(uint Doc, Guid Terrain), Entry> Entries = new();
    private static readonly ConditionalWeakTable<Mesh, TextureCoordinateStamp> AppliedCoordinates = new();
    private static bool _cachePruned;

    /// <summary>Raised on the UI thread when a terrain's texture finishes composing or fails. The controller redraws on it.</summary>
    public static event Action<uint, Guid>? Changed;

    /// <summary>
    /// The texture to draw <paramref name="mesh"/> with, applying its texture coordinates; null when the
    /// terrain drapes no image or the first texture is still composing. Starts composing when the
    /// images, frames or terrain extent changed.
    /// </summary>
    public static SurfaceImageTexture? Prepare(RhinoDoc doc, TerrainDefinition terrain, Mesh mesh)
    {
        if (!terrain.SurfaceImage.HasReferences || mesh.Vertices.Count == 0)
            return null;

        SurfaceImageTexture? texture = GetTexture(doc, terrain, mesh, out _, out _);
        if (texture != null)
            ApplyTextureCoordinates(mesh, texture.Layout);
        return texture;
    }

    /// <summary>Drapes a texture <see cref="Prepare"/> returned for the whole terrain over one display tile of
    /// it. Never prepare a tile itself: the image is composed for the extent of the mesh it is given.</summary>
    public static void ApplyToTile(Mesh tile, SurfaceImageTexture texture) => ApplyTextureCoordinates(tile, texture.Layout);

    /// <summary>
    /// Like <see cref="Prepare"/>, but only a texture composed for the current frames and extent: while
    /// a recompose is running the viewport keeps showing the previous texture, and baking that would place
    /// the photo where a frame used to be. Null, with <paramref name="problem"/> saying why, when the image
    /// is still composing or could not be prepared; null and no problem when the terrain drapes nothing.
    /// </summary>
    public static SurfaceImageTexture? PrepareForBake(RhinoDoc doc, TerrainDefinition terrain, Mesh mesh, out string? problem)
    {
        problem = null;
        if (!terrain.SurfaceImage.HasReferences || mesh.Vertices.Count == 0)
            return null;

        SurfaceImageTexture? texture = GetTexture(doc, terrain, mesh, out bool current, out bool failed);
        if (texture != null && current)
        {
            ApplyTextureCoordinates(mesh, texture.Layout);
            return texture;
        }

        problem = failed
            ? $"the surface image could not be prepared ({Describe(doc, terrain)}), so the terrain baked in its colour."
            : "the surface image is still being prepared, so the terrain baked in its colour. Bake again once it shows.";
        return null;
    }

    /// <summary>Forget the resolved frames, so the next draw reads them again (an object moved or changed).</summary>
    public static void Invalidate(RhinoDoc doc, Guid terrainId)
    {
        lock (Gate)
        {
            if (Entries.TryGetValue((doc.RuntimeSerialNumber, terrainId), out Entry? entry))
                entry.Sources = null;
        }
    }

    /// <summary>True when the object or one of the layers is among the terrain's surface images.</summary>
    public static bool References(TerrainDefinition terrain, Guid objectId, IEnumerable<string?> layerPaths)
    {
        SourceReferenceSet set = terrain.SurfaceImage;
        if (!set.HasReferences)
            return false;

        return set.ObjectIds.Contains(objectId) ||
               layerPaths.Any(path => !string.IsNullOrWhiteSpace(path) &&
                                      set.LayerPaths.Contains(path!, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>One line for the panel: what is draped and at what resolution, or why nothing is.</summary>
    public static string? Describe(RhinoDoc doc, TerrainDefinition terrain)
    {
        if (!terrain.SurfaceImage.HasReferences)
            return null;

        lock (Gate)
        {
            if (!Entries.TryGetValue((doc.RuntimeSerialNumber, terrain.TerrainId), out Entry? entry))
                return "Shown once the terrain is built.";

            var parts = new List<string>();
            if (entry.Error != null)
                parts.Add(entry.Error);
            else if (entry.Pending != null)
                parts.Add("Preparing image...");
            else if (entry.Ready != null)
            {
                SurfaceImageTexture ready = entry.Ready.Texture;
                SurfaceImageLayout layout = ready.Layout;
                string units = doc.GetUnitSystemName(true, false, false, true);
                parts.Add(
                    $"{ready.ImageCount} {(ready.ImageCount == 1 ? "image" : "images")}, " +
                    $"{layout.PixelSize.ToString("0.###", System.Globalization.CultureInfo.CurrentCulture)} {units} pixels " +
                    $"({layout.PixelWidth:N0} x {layout.PixelHeight:N0})");
            }

            if (entry.SourceProblems.Count > 0)
                parts.Add(string.Join(" ", entry.SourceProblems));
            return parts.Count == 0 ? null : string.Join(" ", parts);
        }
    }

    /// <summary>
    /// A display material showing the texture, at the terrain's opacity. Cached per texture, because
    /// a <see cref="DisplayMaterial"/> loads its bitmap when the texture is set.
    /// </summary>
    public static DisplayMaterial GetDisplayMaterial(SurfaceImageTexture texture, double transparency)
    {
        lock (Gate)
        {
            var key = (texture.TexturePath, transparency);
            if (DisplayMaterials.TryGetValue(key, out DisplayMaterial? material))
                return material;

            if (DisplayMaterials.Count > 8)
                DisplayMaterials.Clear();

            material = new DisplayMaterial(System.Drawing.Color.White, transparency);
            material.SetBitmapTexture(texture.TexturePath, front: true);
            material.SetBitmapTexture(texture.TexturePath, front: false);
            DisplayMaterials[key] = material;
            return material;
        }
    }

    private static readonly Dictionary<(string, double), DisplayMaterial> DisplayMaterials = new();

    /// <summary>A plain Rhino material with the texture as its bitmap, for render meshes and bake.</summary>
    public static Material CreateMaterial(SurfaceImageTexture texture, double transparency, string name) =>
        CreateMaterial(texture.TexturePath, transparency, name);

    /// <summary>A plain Rhino material showing the image file at <paramref name="texturePath"/>.</summary>
    public static Material CreateMaterial(string texturePath, double transparency, string name)
    {
        var material = new Material
        {
            Name = name,
            DiffuseColor = System.Drawing.Color.White,
            Transparency = transparency
        };
        material.SetBitmapTexture(texturePath);
        return material;
    }

    /// <summary>
    /// The file a baked terrain's material should reference: a copy of the texture in a folder beside
    /// the saved .3dm ("{document} MoleHill images"), so the reference stays external and keeps working
    /// when the document and that folder move together. The per-user cache is no home for it: it is
    /// local to this machine and pruned. An unsaved document has no folder yet, so it gets the cache
    /// file and null for <paramref name="folder"/>, and the caller says so.
    /// </summary>
    public static string PlaceForBake(RhinoDoc doc, SurfaceImageTexture texture, string terrainName, out string? folder)
    {
        folder = null;
        if (string.IsNullOrEmpty(doc.Path) || Path.GetDirectoryName(doc.Path) is not { Length: > 0 } documentDirectory)
            return texture.TexturePath;

        folder = Path.Combine(documentDirectory, Path.GetFileNameWithoutExtension(doc.Path) + " MoleHill images");
        string key = Path.GetFileNameWithoutExtension(texture.TexturePath);
        bool partial = key.EndsWith("-partial", StringComparison.Ordinal);
        string safeName = string.Concat(terrainName.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
        string target = Path.Combine(folder, $"{(safeName.Length > 0 ? safeName : "Terrain")} {key[..Math.Min(8, key.Length)]}{(partial ? "-partial" : "")}{Path.GetExtension(texture.TexturePath)}");
        try
        {
            Directory.CreateDirectory(folder);
            // A complete mosaic is fixed by its key; a partial one may differ between attempts.
            if (partial || !File.Exists(target))
                File.Copy(texture.TexturePath, target, overwrite: true);
            return target;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            RhinoApp.WriteLine($"MoleHill: the surface image could not be written beside the document ({ex.Message}), so the baked terrain references the image cache.");
            folder = null;
            return texture.TexturePath;
        }
    }

    private static SurfaceImageTexture? GetTexture(RhinoDoc doc, TerrainDefinition terrain, Mesh mesh, out bool current, out bool failed)
    {
        var entryKey = (doc.RuntimeSerialNumber, terrain.TerrainId);
        string setSignature = Signature(terrain.SurfaceImage);
        Entry entry;
        lock (Gate)
        {
            if (!Entries.TryGetValue(entryKey, out entry!))
            {
                entry = new Entry();
                Entries[entryKey] = entry;
            }
        }

        // Frames are read on the UI thread (the document is not thread-safe), once per change.
        if (entry.Sources == null || entry.SourceSignature != setSignature)
        {
            var problems = new List<string>();
            List<FrameSource> sources = ResolveSources(doc, terrain.SurfaceImage, problems);
            lock (Gate)
            {
                entry.Sources = sources;
                entry.SourceSignature = setSignature;
                entry.SourceProblems = problems;
            }
        }

        PlanRect extent = QuantizedExtent(mesh.GetBoundingBox(accurate: false));
        var fill = System.Drawing.Color.FromArgb(terrain.TerrainColorArgb);
        string key = CompositionKey(entry.Sources!, extent, fill);
        lock (Gate)
        {
            current = entry.Ready?.Key == key;
            failed = entry.FailedKey == key;
            if (current || failed || entry.Pending == key)
                return entry.Ready?.Texture;

            entry.Pending = key;
        }

        uint docSerial = doc.RuntimeSerialNumber;
        Guid terrainId = terrain.TerrainId;
        List<FrameSource> captured = entry.Sources!;
        Task.Run(() =>
        {
            SurfaceImageTexture? texture = null;
            string? error;
            try
            {
                texture = Compose(captured, extent, fill, key, out error);
            }
            catch (Exception ex)
            {
                // Any exception at all: an escaped one would leave the entry Pending, and a Pending key is
                // never composed again, so the terrain would say "Preparing image..." for good.
                error = $"The surface image could not be prepared: {ex.Message}";
            }

            lock (Gate)
            {
                if (!Entries.TryGetValue((docSerial, terrainId), out Entry? current) || current.Pending != key)
                    return;

                current.Pending = null;
                current.Error = error;
                if (texture != null)
                {
                    current.Ready = new ReadyTexture(key, texture);
                    current.FailedKey = null;
                }
                else
                {
                    // Without a texture the terrain draws in its colour; do not retry until something changes.
                    current.Ready = null;
                    current.FailedKey = key;
                }
            }

            // The controller redraws the terrain on this; the panel refreshes its status line.
            RhinoApp.InvokeOnUiThread(new Action(() => Changed?.Invoke(docSerial, terrainId)));
        });

        return entry.Ready?.Texture;
    }

    private static SurfaceImageTexture? Compose(
        IReadOnlyList<FrameSource> sources,
        PlanRect extent,
        System.Drawing.Color fill,
        string key,
        out string? error)
    {
        error = null;
        if (sources.Count == 0)
        {
            error = "No usable image.";
            return null;
        }

        var sized = new List<(FrameSource Source, SurfaceImageSourceSize Size)>();
        var problems = new List<string>();
        foreach (FrameSource source in sources)
        {
            if (!RasterImageDecoder.TryReadSize(source.Path, out int width, out int height, out string? sizeError))
            {
                problems.Add(sizeError ?? $"'{Path.GetFileName(source.Path)}' could not be read.");
                continue;
            }

            sized.Add((source, new SurfaceImageSourceSize(source.Frame, width, height)));
        }

        // Coarsest first: the finer photo is drawn last, on top, wherever two overlap.
        sized.Sort((a, b) => b.Size.Frame.PixelSize(b.Size.Width, b.Size.Height)
            .CompareTo(a.Size.Frame.PixelSize(a.Size.Width, a.Size.Height)));

        if (!SurfaceImageLayout.TryPlan(extent, sized.Select(item => item.Size).ToList(), SurfaceImageLayout.DefaultMaxSide, out SurfaceImageLayout? layout) ||
            layout == null)
        {
            error = problems.Count > 0 ? string.Join(" ", problems) : "No image overlaps the terrain in plan.";
            return null;
        }

        int imageCount = sized.Count(item => layout.PlanSource(item.Size) != null);
        // The key names the inputs, not the result: a mosaic missing an image that could not be read or
        // decoded (out of memory, a file in use) must not be found under it later, or that image is never
        // tried again. Nor may such a run reuse the complete file: its layout was planned without the image.
        bool incomplete = sized.Count < sources.Count;
        string path = Path.Combine(CacheDirectory(), key + ".jpg");
        if (!incomplete && File.Exists(path))
        {
            error = problems.Count > 0 ? string.Join(" ", problems) : null;
            return new SurfaceImageTexture(path, layout, imageCount);
        }

        var layers = new List<SurfaceImageLayer>();
        foreach ((FrameSource source, SurfaceImageSourceSize size) in sized)
        {
            if (layout.PlanSource(size) is not { } request)
                continue;

            if (!RasterImageDecoder.TryDecode(source.Path, request.Window, request.OutputWidth, request.OutputHeight, out RgbaRaster? raster, out string? decodeError) ||
                raster == null)
            {
                problems.Add(decodeError ?? $"'{Path.GetFileName(source.Path)}' could not be decoded.");
                incomplete = true;
                continue;
            }

            layers.Add(new SurfaceImageLayer(request.Frame, raster));
        }

        if (layers.Count == 0)
        {
            error = problems.Count > 0 ? string.Join(" ", problems) : "No image overlaps the terrain in plan.";
            return null;
        }

        if (incomplete)
            path = Path.Combine(CacheDirectory(), key + "-partial.jpg");

        RgbaRaster mosaic = SurfaceImageMosaic.Compose(layout, layers, fill.R, fill.G, fill.B);
        WriteJpeg(mosaic, path);
        error = problems.Count > 0 ? string.Join(" ", problems) : null;
        return new SurfaceImageTexture(path, layout, layers.Count);
    }

    private static List<FrameSource> ResolveSources(RhinoDoc doc, SourceReferenceSet set, List<string> problems)
    {
        var sources = new List<FrameSource>();
        foreach (RhinoObject obj in RhinoSourceResolver.ResolveObjects(doc, set))
        {
            string name = string.IsNullOrWhiteSpace(obj.Attributes.Name) ? "An image object" : $"'{obj.Attributes.Name}'";
            Surface? surface = obj.Geometry switch
            {
                Brep brep when brep.Faces.Count == 1 => brep.Faces[0].UnderlyingSurface(),
                Surface value => value,
                _ => null
            };
            if (surface == null || !surface.TryGetPlane(out _))
            {
                problems.Add($"{name} is not a picture frame or planar surface.");
                continue;
            }

            string? path = TerrainBuildSnapshotBuilder.GetBitmapTexturePath(doc, obj);
            if (string.IsNullOrWhiteSpace(path))
            {
                problems.Add($"{name} carries no image.");
                continue;
            }

            var file = new FileInfo(path);
            if (!file.Exists)
            {
                problems.Add($"Image '{Path.GetFileName(path)}' was not found at {Path.GetDirectoryName(path)}.");
                continue;
            }

            // A picture frame maps its image across the surface's parameter domain, bottom-left at
            // (u0, v0): the same reading DemSurfaceSampler uses for a DEM frame.
            Interval u = surface.Domain(0);
            Interval v = surface.Domain(1);
            Point3d origin = surface.PointAt(u.T0, v.T0);
            Point3d right = surface.PointAt(u.T1, v.T0);
            Point3d top = surface.PointAt(u.T0, v.T1);
            var frame = new ImageFrame(origin.X, origin.Y, right.X - origin.X, right.Y - origin.Y, top.X - origin.X, top.Y - origin.Y);
            if (!frame.IsValid)
            {
                problems.Add($"{name} is stood on edge in plan.");
                continue;
            }

            sources.Add(new FrameSource(file.FullName, frame, file.Length, file.LastWriteTimeUtc.Ticks));
        }

        return sources;
    }

    private static void ApplyTextureCoordinates(Mesh mesh, SurfaceImageLayout layout)
    {
        lock (Gate)
        {
            if (AppliedCoordinates.TryGetValue(mesh, out TextureCoordinateStamp? stamp) &&
                ReferenceEquals(stamp.Layout, layout) &&
                stamp.VertexCount == mesh.Vertices.Count &&
                mesh.TextureCoordinates.Count == mesh.Vertices.Count)
                return;

            var coordinates = new Point2f[mesh.Vertices.Count];
            for (int i = 0; i < coordinates.Length; i++)
            {
                // Double-precision vertices: a georeferenced terrain sits far from the origin.
                Point3d vertex = mesh.Vertices.Point3dAt(i);
                layout.TextureCoordinate(vertex.X, vertex.Y, out float u, out float v);
                coordinates[i] = new Point2f(u, v);
            }

            mesh.TextureCoordinates.SetTextureCoordinates(coordinates);
            AppliedCoordinates.AddOrUpdate(mesh, new TextureCoordinateStamp(layout, mesh.Vertices.Count));
        }
    }

    /// <summary>
    /// The mesh's plan bounds, widened onto a power-of-two grid a sixty-fourth of its size, so an edit
    /// that nudges the terrain's edge does not recompose the texture.
    /// </summary>
    private static PlanRect QuantizedExtent(BoundingBox box)
    {
        double size = Math.Max(box.Max.X - box.Min.X, box.Max.Y - box.Min.Y);
        double step = size > 0.0 && double.IsFinite(size) ? Math.Pow(2.0, Math.Ceiling(Math.Log2(size / 64.0))) : 1.0;
        return new PlanRect(
            Math.Floor(box.Min.X / step) * step,
            Math.Floor(box.Min.Y / step) * step,
            Math.Max(Math.Ceiling(box.Max.X / step) * step, (Math.Floor(box.Min.X / step) + 1) * step),
            Math.Max(Math.Ceiling(box.Max.Y / step) * step, (Math.Floor(box.Min.Y / step) + 1) * step));
    }

    private static string CompositionKey(IReadOnlyList<FrameSource> sources, PlanRect extent, System.Drawing.Color fill)
    {
        var text = new StringBuilder();
        // The version changes whenever decoding does (v2: black collars masked; v3: seeded from the image border; v4: judged on a whole-image overview), so no stale texture is reused.
        text.Append("v4|").Append(SurfaceImageLayout.DefaultMaxSide).Append('|');
        text.Append(FormattableString.Invariant($"{extent.MinX:R},{extent.MinY:R},{extent.MaxX:R},{extent.MaxY:R}|{fill.R},{fill.G},{fill.B}"));
        foreach (FrameSource source in sources)
        {
            ImageFrame f = source.Frame;
            text.Append('|').Append(source.Path.ToUpperInvariant()).Append(',').Append(source.Length).Append(',').Append(source.WriteTicks);
            text.Append(FormattableString.Invariant($",{f.OriginX:R},{f.OriginY:R},{f.UX:R},{f.UY:R},{f.VX:R},{f.VY:R}"));
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()));
        return Convert.ToHexString(hash, 0, 12).ToLowerInvariant();
    }

    private static string Signature(SourceReferenceSet set) =>
        string.Join(",", set.ObjectIds) + "|" + string.Join(",", set.LayerPaths);

    private static string CacheDirectory()
    {
        string directory = Path.Combine(
            System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
            "MoleHill",
            "SurfaceImages");
        Directory.CreateDirectory(directory);
        if (!_cachePruned)
        {
            _cachePruned = true;
            DateTime cutoff = DateTime.UtcNow.AddDays(-CacheRetentionDays);
            foreach (string file in Directory.EnumerateFiles(directory, "*.*"))
            {
                try
                {
                    if (File.GetLastAccessTimeUtc(file) < cutoff && File.GetLastWriteTimeUtc(file) < cutoff)
                        File.Delete(file);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                }
            }
        }

        return directory;
    }

    /// <summary>
    /// The mosaic is opaque (the terrain colour fills what no image covers), so JPEG loses nothing a PNG
    /// would keep and is a tenth of the size. That matters twice: Rhino loads the file to draw it, and
    /// Rhino embeds a baked material's texture in the .3dm on save.
    /// </summary>
    private static void WriteJpeg(RgbaRaster raster, string path)
    {
        using var bitmap = new System.Drawing.Bitmap(raster.Width, raster.Height, PixelFormat.Format24bppRgb);
        BitmapData data = bitmap.LockBits(
            new System.Drawing.Rectangle(0, 0, raster.Width, raster.Height),
            ImageLockMode.WriteOnly,
            PixelFormat.Format24bppRgb);
        try
        {
            var row = new byte[data.Stride];
            for (int y = 0; y < raster.Height; y++)
            {
                int source = y * raster.Width * 4;
                for (int x = 0; x < raster.Width; x++, source += 4)
                {
                    row[x * 3] = raster.Pixels[source + 2];
                    row[(x * 3) + 1] = raster.Pixels[source + 1];
                    row[(x * 3) + 2] = raster.Pixels[source];
                }

                Marshal.Copy(row, 0, data.Scan0 + (y * data.Stride), data.Stride);
            }
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        // Write beside, then move into place: a reader never sees half a file.
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().First(encoder => encoder.FormatID == ImageFormat.Jpeg.Guid);
        using var parameters = new EncoderParameters(1);
        parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, JpegQuality);
        bitmap.Save(temporary, codec, parameters);
        File.Move(temporary, path, overwrite: true);
    }

    private const long JpegQuality = 90L;

    private sealed record FrameSource(string Path, ImageFrame Frame, long Length, long WriteTicks);

    private sealed record ReadyTexture(string Key, SurfaceImageTexture Texture);

    private sealed record TextureCoordinateStamp(SurfaceImageLayout Layout, int VertexCount);

    private sealed class Entry
    {
        public List<FrameSource>? Sources;
        public string? SourceSignature;
        public List<string> SourceProblems = new();
        public ReadyTexture? Ready;
        public string? Pending;
        public string? FailedKey;
        public string? Error;
    }
}
