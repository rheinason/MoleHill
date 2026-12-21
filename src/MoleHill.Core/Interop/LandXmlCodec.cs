using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace MoleHill.Core.Interop;

/// <summary>
/// Reads and writes LandXML TIN surfaces. Reading keeps only visible faces and also reads each surface's SourceData
/// (breaklines, boundaries, contours); writing includes source geometry, measurements and plan features.
/// </summary>
public static class LandXmlCodec
{
    public static TinSurfaceData Read(string xml)
    {
        IReadOnlyList<TinSurfaceData> surfaces = ReadAll(xml);
        return surfaces.Count switch
        {
            1 => surfaces[0],
            _ => throw new FormatException($"LandXML contains {surfaces.Count} surfaces; use ReadAll to select or import them all.")
        };
    }

    public static IReadOnlyList<TinSurfaceData> ReadAll(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
            throw new ArgumentException("LandXML content is empty.", nameof(xml));

        using var textReader = new StringReader(xml);
        return ReadAll(textReader);
    }

    public static IReadOnlyList<TinSurfaceData> ReadAll(TextReader textReader)
    {
        ArgumentNullException.ThrowIfNull(textReader);

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreWhitespace = true
        };
        var surfaces = new List<TinSurfaceData>();
        bool moleHill = false;
        int? epsg = null;
        LandXmlLinearUnit linearUnit = LandXmlLinearUnit.Meter;
        using XmlReader reader = XmlReader.Create(textReader, settings);
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element)
                continue;

            if (reader.LocalName is "Metric" or "Imperial")
            {
                linearUnit = ParseLinearUnit(reader.LocalName, reader.GetAttribute("linearUnit"));
                continue;
            }

            if (reader.Depth == 1 && reader.LocalName == "Application")
                moleHill = reader.GetAttribute("name") == "MoleHill";
            if (reader.Depth == 1 && reader.LocalName == "CoordinateSystem" &&
                int.TryParse(reader.GetAttribute("epsgCode"), out int code))
                epsg = code;
            if (moleHill && surfaces.Count == 1 && reader.LocalName == "PlanFeature")
            {
                using var feature = reader.ReadSubtree();
                ReadZone(XElement.Load(feature), surfaces[0]);
                continue;
            }
            if (reader.LocalName != "Surface")
                continue;

            using XmlReader subtree = reader.ReadSubtree();
            XElement surfaceElement = XElement.Load(subtree, LoadOptions.None);
            var surface = ParseSurface(surfaceElement, linearUnit);
            surface.IsMoleHillExport = moleHill;
            surface.EpsgCode = epsg;
            surfaces.Add(surface);
        }

        if (surfaces.Count == 0)
            throw new FormatException("LandXML contains no Surface element.");
        return surfaces;
    }

    private static void ReadZone(XElement feature, TinSurfaceData surface)
    {
        XNamespace ns = feature.Name.Namespace;
        var vertices = new List<TinSurfaceVertex>();
        foreach (var line in feature.Elements(ns + "CoordGeom").Elements(ns + "Line"))
        {
            foreach (string tag in new[] { "Start", "End" })
            {
                var values = line.Element(ns + tag)?.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (values?.Length != 2 || !TryParse(values[0], out double y) || !TryParse(values[1], out double x)
                    || !double.IsFinite(x) || !double.IsFinite(y))
                    return;
                var vertex = new TinSurfaceVertex(x, y, 0);
                if (tag == "Start" && vertices.Count > 0)
                {
                    if (vertices[^1] != vertex)
                        return;
                }
                else
                    vertices.Add(vertex);
            }
        }
        if (vertices.Count >= 4 && vertices[0] == vertices[^1])
            surface.Zones.Add(new((string?)feature.Attribute("name"), (string?)feature.Attribute("desc"),
                null, false, vertices));
    }

    public static string Write(TinSurfaceData surface)
    {
        using var stream = new MemoryStream();
        Write(surface, stream);
        return System.Text.Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    public static void Write(TinSurfaceData surface, Stream output)
    {
        ArgumentNullException.ThrowIfNull(surface);
        ValidateSurface(surface);
        if (surface.EpsgCode is <= 0 or > 32767)
            throw new FormatException("Expected a LandXML EPSG code between 1 and 32767.");

        const string ns = "http://www.landxml.org/schema/LandXML-1.2";
        var now = DateTime.UtcNow;
        using var xml = XmlWriter.Create(output, new XmlWriterSettings
        {
            Encoding = new System.Text.UTF8Encoding(false), Indent = true
        });
        void Start(string tag) => xml.WriteStartElement(tag, ns);
        void Attr(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                xml.WriteAttributeString(key, value);
        }
        void End() => xml.WriteEndElement();
        Start("LandXML");
        Attr("version", "1.2");
        Attr("date", now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Attr("time", now.ToString("HH:mm:ss'Z'", CultureInfo.InvariantCulture));
        CreateUnitsElement(ns, surface.LinearUnit).WriteTo(xml);
        if (surface.EpsgCode is int code)
        {
            Start("CoordinateSystem");
            Attr("name", "EPSG:" + XmlConvert.ToString(code));
            Attr("epsgCode", XmlConvert.ToString(code));
            End();
        }
        Start("Application");
        Attr("name", "MoleHill");
        Attr("version", typeof(LandXmlCodec).Assembly.GetName().Version?.ToString());
        Attr("timeStamp", XmlConvert.ToString(now, XmlDateTimeSerializationMode.Utc));
        End();
        Start("Surfaces");
        Start("Surface");
        Attr("name", string.IsNullOrWhiteSpace(surface.Name) ? "Surface" : surface.Name);
        Attr("desc", surface.CoordinateDescription);
        var boundaries = surface.Boundaries;
        if (boundaries.Count == 0 && surface.Triangles.Count > 0)
            boundaries = TinSurfaceBorder.Loops(surface).OrderBy(loop => loop.Depth)
                .Select(loop => new TinSurfaceSourceLine(null, null,
                    loop.IsHole ? "void" : loop.Depth == 0 ? "outer" : "island", true, loop.Vertices)).ToList();

        void Sources(string tag, IReadOnlyList<TinSurfaceSourceLine> lines)
        {
            if (lines.Count == 0)
                return;
            Start(tag == "Boundary" ? "Boundaries" : tag + "s");
            foreach (var line in lines)
            {
                if (line.Vertices.Count < 2)
                    throw new FormatException($"LandXML {tag} requires at least two vertices.");
                Start(tag);
                Attr("name", line.Name);
                Attr("desc", line.Description);
                if (tag == "Boundary")
                {
                    Attr("bndType", line.Kind ?? "outer");
                    Attr("edgeTrim", "true");
                }
                else if (tag == "Breakline")
                    Attr("brkType", line.Kind ?? "standard");
                else if (line.HasElevation)
                    Attr("elev", Format(line.Vertices[0].Z));
                bool includeZ = line.HasElevation && tag != "Contour";
                Start(includeZ ? "PntList3D" : "PntList2D");
                for (int i = 0; i < line.Vertices.Count; i++)
                {
                    var v = line.Vertices[i];
                    if (tag == "Contour" && line.HasElevation && v.Z != line.Vertices[0].Z)
                        throw new FormatException("LandXML contours require a constant elevation.");
                    if (i > 0)
                        xml.WriteString(" ");
                    xml.WriteString(Coordinates(v, includeZ));
                }
                End();
                End();
            }
            End();
        }

        Start("SourceData");
        Sources("Boundary", boundaries);
        Sources("Breakline", surface.Breaklines);
        Sources("Contour", surface.Contours);
        End();
        Start("Definition");
        Attr("surfType", "TIN");
        WriteStatistics(xml, surface);
        Start("Pnts");
        foreach (var p in surface.Points)
        {
            Start("P");
            Attr("id", XmlConvert.ToString(p.Id));
            xml.WriteString(Coordinates(new(p.X, p.Y, p.Z), true));
            End();
        }
        End();
        Start("Faces");
        foreach (var f in surface.Triangles)
            xml.WriteElementString("F", ns, FormattableString.Invariant($"{f.A} {f.B} {f.C}"));
        End();
        End();
        End();
        End();

        // Zones describe land cover, never a void or an elevation input.
        if (surface.Zones.Count > 0)
        {
            Start("PlanFeatures");
            foreach (var zone in surface.Zones)
            {
                if (zone.Vertices.Count < 4 || zone.Vertices[0] != zone.Vertices[^1])
                    throw new FormatException("LandXML zone outlines must be closed.");
                Start("PlanFeature");
                Attr("name", zone.Name ?? "Zone");
                Attr("desc", zone.Description);
                Start("CoordGeom");
                for (int i = 1; i < zone.Vertices.Count; i++)
                {
                    Start("Line");
                    xml.WriteElementString("Start", ns, Coordinates(zone.Vertices[i - 1], false));
                    xml.WriteElementString("End", ns, Coordinates(zone.Vertices[i], false));
                    End();
                }
                End();
                End();
            }
            End();
        }
        End();
    }

    private static string Coordinates(TinSurfaceVertex v, bool includeZ) =>
        Format(v.Y) + " " + Format(v.X) + (includeZ ? " " + Format(v.Z) : "");

    private static void WriteStatistics(XmlWriter xml, TinSurfaceData surface)
    {
        if (surface.Triangles.Count == 0)
            return;
        var points = surface.Points.ToDictionary(p => p.Id);
        double plan = 0, area = 0, min = double.PositiveInfinity, max = double.NegativeInfinity;
        foreach (var f in surface.Triangles)
        {
            var a = points[f.A];
            var b = points[f.B];
            var c = points[f.C];
            min = Math.Min(min, Math.Min(a.Z, Math.Min(b.Z, c.Z)));
            max = Math.Max(max, Math.Max(a.Z, Math.Max(b.Z, c.Z)));
            double ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z;
            double vx = c.X - a.X, vy = c.Y - a.Y, vz = c.Z - a.Z;
            double x = uy * vz - uz * vy, y = uz * vx - ux * vz, z = ux * vy - uy * vx;
            plan += Math.Abs(z) / 2;
            area += Math.Sqrt(x * x + y * y + z * z) / 2;
        }
        // The units block declares square metres or square feet regardless of linear unit.
        double scale = LandXmlLinearUnits.MetersPerUnit(surface.LinearUnit);
        if (surface.LinearUnit is LandXmlLinearUnit.Foot or LandXmlLinearUnit.UsSurveyFoot
            or LandXmlLinearUnit.Inch or LandXmlLinearUnit.Mile)
            scale /= 0.3048;
        xml.WriteAttributeString("area2DSurf", Format(plan * scale * scale));
        xml.WriteAttributeString("area3DSurf", Format(area * scale * scale));
        xml.WriteAttributeString("elevMin", Format(min));
        xml.WriteAttributeString("elevMax", Format(max));
    }
    private static TinSurfaceData ParseSurface(XElement surface, LandXmlLinearUnit linearUnit)
    {
        var result = new TinSurfaceData
        {
            Name = (string?)surface.Attribute("name") ?? "Surface",
            LinearUnit = linearUnit
        };
        XElement? definition = surface.Elements().FirstOrDefault(e => e.Name.LocalName == "Definition");
        if (definition == null)
            throw new FormatException($"LandXML surface '{result.Name}' contains no TIN Definition.");

        XElement? pnts = definition.Elements().FirstOrDefault(e => e.Name.LocalName == "Pnts");
        if (pnts == null)
            throw new FormatException($"LandXML surface '{result.Name}' contains no points.");

        foreach (XElement point in pnts.Elements().Where(e => e.Name.LocalName == "P"))
        {
            string[] values = point.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (values.Length < 3 || !int.TryParse((string?)point.Attribute("id"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                throw new FormatException("LandXML contains a point with an invalid id or coordinate list.");

            // LandXML is Northing, Easting, Elevation. The DTO is Cartesian X, Y, Z.
            double y = Parse(values[0]);
            double x = Parse(values[1]);
            double z = Parse(values[2]);
            result.Points.Add(new TinSurfacePoint(id, x, y, z));
        }

        XElement? faces = definition.Elements().FirstOrDefault(e => e.Name.LocalName == "Faces");
        if (faces != null)
        {
            foreach (XElement face in faces.Elements().Where(e => e.Name.LocalName == "F"))
            {
                string[] ids = face.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (ids.Length != 3)
                    throw new FormatException("LandXML contains a face that is not triangular.");
                // i="1" marks an invisible face: outside the surface's boundary, or Civil 3D's hull fill
                // between a corridor's edges. Importing it spreads slivers across everything the surface wraps.
                if ((string?)face.Attribute("i") == "1")
                {
                    result.HiddenTriangleCount++;
                    continue;
                }
                result.Triangles.Add(new TinSurfaceTriangle(ParseInt(ids[0]), ParseInt(ids[1]), ParseInt(ids[2])));
            }
        }

        XElement? sourceData = surface.Elements().FirstOrDefault(e => e.Name.LocalName == "SourceData");
        if (sourceData != null)
            ParseSourceData(sourceData, result);

        ValidateSurface(result);
        return result;
    }

    private static void ParseSourceData(XElement sourceData, TinSurfaceData result)
    {
        foreach (XElement group in sourceData.Elements())
        {
            switch (group.Name.LocalName)
            {
                case "Breaklines":
                    foreach (XElement line in group.Elements().Where(e => e.Name.LocalName == "Breakline"))
                        AddSourceLine(result.Breaklines, line, (string?)line.Attribute("brkType"), elevation: null);
                    break;
                case "Boundaries":
                    foreach (XElement line in group.Elements().Where(e => e.Name.LocalName == "Boundary"))
                        AddSourceLine(result.Boundaries, line, (string?)line.Attribute("bndType"), elevation: null);
                    break;
                case "Contours":
                    foreach (XElement line in group.Elements().Where(e => e.Name.LocalName == "Contour"))
                    {
                        double? elevation = double.TryParse((string?)line.Attribute("elev"), NumberStyles.Float,
                            CultureInfo.InvariantCulture, out double elev) ? elev : null;
                        AddSourceLine(result.Contours, line, kind: null, elevation);
                    }
                    break;
            }
        }
    }

    /// <summary>
    /// Reads a source polyline's PntList3D (or PntList2D, lifted to <paramref name="elevation"/> when the element
    /// gives one). Like <c>P</c>, each vertex is Northing, Easting[, Elevation]. A list that is malformed or has fewer
    /// than two vertices is skipped: source data is a bonus on top of the TIN, never a reason to refuse the file.
    /// </summary>
    private static void AddSourceLine(List<TinSurfaceSourceLine> target, XElement line, string? kind, double? elevation)
    {
        XElement? list3 = line.Elements().FirstOrDefault(e => e.Name.LocalName == "PntList3D");
        XElement? list2 = list3 == null ? line.Elements().FirstOrDefault(e => e.Name.LocalName == "PntList2D") : null;
        XElement? list = list3 ?? list2;
        if (list == null)
            return;

        int stride = list3 != null ? 3 : 2;
        string[] values = list.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (values.Length % stride != 0 || values.Length / stride < 2)
            return;

        var vertices = new List<TinSurfaceVertex>(values.Length / stride);
        for (int i = 0; i < values.Length; i += stride)
        {
            if (!TryParse(values[i], out double y) || !TryParse(values[i + 1], out double x))
                return;
            double z = elevation ?? 0;
            if (stride == 3 && !TryParse(values[i + 2], out z))
                return;
            if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z))
                return;
            vertices.Add(new TinSurfaceVertex(x, y, z));
        }

        target.Add(new TinSurfaceSourceLine(
            (string?)line.Attribute("name"),
            (string?)line.Attribute("desc"),
            kind,
            HasElevation: stride == 3 || elevation.HasValue,
            vertices));
    }

    private static bool TryParse(string value, out double result) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result);

    private static void ValidateSurface(TinSurfaceData surface)
    {
        if (surface.Points.Count < 3)
            throw new FormatException("LandXML surface contains fewer than three points.");

        var pointIds = new HashSet<int>();
        foreach (TinSurfacePoint point in surface.Points)
        {
            if (!pointIds.Add(point.Id))
                throw new FormatException($"LandXML surface contains duplicate point id {point.Id}.");
            if (!double.IsFinite(point.X) || !double.IsFinite(point.Y) || !double.IsFinite(point.Z))
                throw new FormatException($"LandXML point {point.Id} contains a non-finite coordinate.");
        }

        foreach (TinSurfaceTriangle face in surface.Triangles)
        {
            if (face.A == face.B || face.B == face.C || face.C == face.A)
                throw new FormatException("LandXML surface contains a face with duplicate point references.");
            if (!pointIds.Contains(face.A) || !pointIds.Contains(face.B) || !pointIds.Contains(face.C))
                throw new FormatException("LandXML surface contains a face that references a missing point id.");
        }
    }

    private static XElement CreateUnitsElement(XNamespace ns, LandXmlLinearUnit unit)
    {
        bool metric = unit is LandXmlLinearUnit.Millimeter or LandXmlLinearUnit.Centimeter or
            LandXmlLinearUnit.Meter or LandXmlLinearUnit.Kilometer;
        string linearUnit = unit switch
        {
            LandXmlLinearUnit.Millimeter => "millimeter",
            LandXmlLinearUnit.Centimeter => "centimeter",
            LandXmlLinearUnit.Meter => "meter",
            LandXmlLinearUnit.Kilometer => "kilometer",
            LandXmlLinearUnit.Inch => "inch",
            LandXmlLinearUnit.Foot => "foot",
            LandXmlLinearUnit.UsSurveyFoot => "USSurveyFoot",
            LandXmlLinearUnit.Mile => "mile",
            _ => throw new ArgumentOutOfRangeException(nameof(unit))
        };

        XElement unitSystem = metric
            ? new XElement(ns + "Metric",
                new XAttribute("areaUnit", "squareMeter"),
                new XAttribute("linearUnit", linearUnit),
                new XAttribute("volumeUnit", "cubicMeter"),
                new XAttribute("temperatureUnit", "celsius"),
                new XAttribute("pressureUnit", "milliBars"),
                new XAttribute("diameterUnit", "millimeter"),
                new XAttribute("angularUnit", "decimal degrees"),
                new XAttribute("directionUnit", "decimal degrees"))
            : new XElement(ns + "Imperial",
                new XAttribute("areaUnit", "squareFoot"),
                new XAttribute("linearUnit", linearUnit),
                new XAttribute("volumeUnit", "cubicYard"),
                new XAttribute("temperatureUnit", "fahrenheit"),
                new XAttribute("pressureUnit", "inchHG"),
                new XAttribute("diameterUnit", "inch"),
                new XAttribute("angularUnit", "decimal degrees"),
                new XAttribute("directionUnit", "decimal degrees"));
        return new XElement(ns + "Units", unitSystem);
    }

    private static LandXmlLinearUnit ParseLinearUnit(string system, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            // Older LandXML producers, including earlier MoleHill builds, sometimes emitted
            // only the unit-system element. Retain the conventional system default.
            return system == "Imperial" ? LandXmlLinearUnit.Foot : LandXmlLinearUnit.Meter;
        }

        string normalized = value.Replace(" ", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
        return normalized switch
        {
            "millimeter" or "millimetre" => LandXmlLinearUnit.Millimeter,
            "centimeter" or "centimetre" => LandXmlLinearUnit.Centimeter,
            "meter" or "metre" => LandXmlLinearUnit.Meter,
            "kilometer" or "kilometre" => LandXmlLinearUnit.Kilometer,
            "inch" => LandXmlLinearUnit.Inch,
            "foot" or "feet" => LandXmlLinearUnit.Foot,
            "ussurveyfoot" or "ussurveyfeet" => LandXmlLinearUnit.UsSurveyFoot,
            "mile" => LandXmlLinearUnit.Mile,
            _ => throw new FormatException($"Unsupported LandXML linear unit '{value}'.")
        };
    }

    private static double Parse(string value) => double.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
    private static int ParseInt(string value) => int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
    private static string Format(double value) => double.IsFinite(value)
        ? value.ToString("R", CultureInfo.InvariantCulture)
        : throw new FormatException("LandXML requires finite coordinates and measurements.");
}
