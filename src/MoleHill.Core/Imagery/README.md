# Imagery

Host-free maths for draping images (orthophotos, site plans) over a terrain. The Rhino host decodes the
files (`Services/Import/RasterImageDecoder`) and owns the cache and materials
(`Services/Display/SurfaceImageService`); nothing here reads a file or references RhinoCommon.

| File | What it is |
|------|------------|
| `ImageFrame.cs` | Where an image lies in plan: a parallelogram, bottom-left at image (0, 0). Maps plan points to image coordinates and back, gives the pixel size, and gives the frame of a sub-window. |
| `PlanRect.cs` | An axis-aligned plan rectangle. |
| `RgbaRaster.cs` | RGBA bytes, rows top-down, straight alpha; premultiplied bilinear sampling in picture-frame coordinates (v up). |
| `SurfaceImageLayout.cs` | The texture's plan grid: always the whole terrain, at the finest overlapping image's pixel size, capped at `DefaultMaxSide`. `TextureCoordinate` gives mesh UVs; `PlanSource` asks a source image only for the window over the terrain, at texture resolution. |
| `SurfaceImageSourceSize.cs`, `PixelWindow.cs`, `SurfaceImageSourceRequest.cs` | A source's frame and size before decoding; a pixel window (rows from the top); the decode request and the frame of what it returns. |
| `SurfaceImageMosaic.cs`, `SurfaceImageLayer.cs` | Composites decoded layers in order (later on top, alpha-blended) over a fill colour into one opaque texture. |

Covering the whole terrain is the design: texture coordinates then never leave [0, 1], so no wrap mode
can repeat a photo across ground it does not show.
