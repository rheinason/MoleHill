using MoleHill.Core.Interop;
using Xunit;

namespace MoleHill.Core.Tests;

public sealed class LandXmlCodecTests
{
    [Fact]
    public void Write_SurveySurface_SeparatesPlanFeaturesAndMeasuresVisibleFaces()
    {
        var surface = new TinSurfaceData { EpsgCode = 25832, Name = "Græs & road", ApplicationVersion = "1.9.0" };
        surface.Points.AddRange(new TinSurfacePoint[]
        {
            new(10, 200000, 900000, 2), new(20, 200003, 900000, 6),
            new(30, 200000, 900002, 2), new(40, 200000, 900003, 99)
        });
        surface.Triangles.Add(new(10, 20, 30));
        var a = new TinSurfaceVertex(200000, 900000, 2);
        var b = new TinSurfaceVertex(200003, 900000, 6);
        var c = new TinSurfaceVertex(200000, 900002, 2);
        surface.Breaklines.Add(new(null, "Kerb", "standard", true, new[] { a, b }));
        surface.Contours.Add(new(null, null, null, true, new[] { a, c }));
        surface.Zones.Add(new("Soft", "Grass", null, false, new[] { a, b, c, a }));

        string xml = LandXmlCodec.Write(surface);
        Assert.Contains("<Application name=\"MoleHill\" version=\"1.9.0\"", xml);
        Assert.Contains("<PntList3D>900000 200000 2 900000 200003 6</PntList3D>", xml);
        Assert.Contains("<Start>900000 200000</Start>", xml);
        Assert.Contains("area2DSurf=\"3\"", xml);
        Assert.Contains("area3DSurf=\"5\"", xml);
        Assert.Contains("elevMax=\"6\"", xml);
        var result = LandXmlCodec.Read(xml);
        Assert.True(result.IsMoleHillExport);
        Assert.Equal(25832, result.EpsgCode);
        Assert.Equal(surface.Name, result.Name);
        Assert.Equal("outer", Assert.Single(result.Boundaries).Kind);
        Assert.Equal(new[] { a, b }, Assert.Single(result.Breaklines).Vertices);
        Assert.Equal(new[] { a, c }, Assert.Single(result.Contours).Vertices);
        Assert.False(Assert.Single(result.Zones).HasElevation);
    }

    [Fact]
    public void Write_Ring_ExportsClosedOuterAndVoid()
    {
        var surface = new TinSurfaceData();
        foreach (var (x, y) in new[] { (0,0), (4,0), (4,4), (0,4), (1,1), (3,1), (3,3), (1,3) })
            surface.Points.Add(new(surface.Points.Count + 1, x, y, 0));
        for (int i = 1; i <= 4; i++)
        {
            int j = i % 4 + 1;
            surface.Triangles.Add(new(i, j, j + 4));
            surface.Triangles.Add(new(i, j + 4, i + 4));
        }
        string xml = LandXmlCodec.Write(surface);
        Assert.DoesNotContain("CoordinateSystem", xml);
        var result = LandXmlCodec.Read(xml);
        Assert.Equal(new[] { "outer", "void" }, result.Boundaries.Select(line => line.Kind));
        Assert.All(result.Boundaries, line => Assert.Equal(line.Vertices[0], line.Vertices[^1]));
        Assert.Equal(surface.Triangles, result.Triangles);
    }

    [Theory]
    [InlineData(LandXmlLinearUnit.Millimeter, 0.001)]
    [InlineData(LandXmlLinearUnit.Meter, 1.0)]
    [InlineData(LandXmlLinearUnit.Foot, 0.3048)]
    [InlineData(LandXmlLinearUnit.UsSurveyFoot, 1200.0 / 3937.0)]
    public void MetersPerUnit_KnownLandXmlUnit_ReturnsConversion(
        LandXmlLinearUnit unit,
        double expected)
    {
        Assert.Equal(expected, LandXmlLinearUnits.MetersPerUnit(unit), 12);
    }

    [Fact]
    public void Read_MetricWithoutLinearUnit_DefaultsToMetersForLegacyCompatibility()
    {
        const string xml = "<LandXML><Units><Metric /></Units><Surfaces><Surface><Definition><Pnts><P id=\"1\">0 0 0</P><P id=\"2\">0 1 0</P><P id=\"3\">1 0 0</P></Pnts><Faces><F>1 2 3</F></Faces></Definition></Surface></Surfaces></LandXML>";

        TinSurfaceData surface = LandXmlCodec.Read(xml);

        Assert.Equal(LandXmlLinearUnit.Meter, surface.LinearUnit);
    }

    [Fact]
    public void WriteRead_RoundTripsTinSurface()
    {
        var source = new TinSurfaceData { Name = "Test" };
        source.Points.AddRange(new[]
        {
            new TinSurfacePoint(1, 0, 0, 10),
            new TinSurfacePoint(2, 10, 0, 11),
            new TinSurfacePoint(3, 0, 10, 12)
        });
        source.Triangles.Add(new TinSurfaceTriangle(1, 2, 3));

        TinSurfaceData result = LandXmlCodec.Read(LandXmlCodec.Write(source));
        Assert.Equal("Test", result.Name);
        Assert.Equal(source.Points, result.Points);
        Assert.Equal(source.Triangles, result.Triangles);
        Assert.Equal(LandXmlLinearUnit.Meter, result.LinearUnit);
    }

    [Fact]
    public void Read_ExternalLandXml_MapsNorthingEastingAndUnitsToCartesianCoordinates()
    {
        const string xml = """
            <LandXML xmlns="http://www.landxml.org/schema/LandXML-1.2" version="1.2">
              <Units><Imperial linearUnit="foot" /></Units>
              <Surfaces><Surface name="External"><Definition surfType="TIN">
                <Pnts>
                  <P id="10">200 100 7</P>
                  <P id="20">200 110 8</P>
                  <P id="30">210 100 9</P>
                </Pnts>
                <Faces><F>10 20 30</F></Faces>
              </Definition></Surface></Surfaces>
            </LandXML>
            """;

        TinSurfaceData result = LandXmlCodec.Read(xml);

        Assert.Equal(LandXmlLinearUnit.Foot, result.LinearUnit);
        Assert.Equal(new TinSurfacePoint(10, 100, 200, 7), result.Points[0]);
    }

    [Fact]
    public void Write_UsesNorthingEastingOrderAndCompleteUnitDeclaration()
    {
        var source = new TinSurfaceData { Name = "Units", LinearUnit = LandXmlLinearUnit.UsSurveyFoot };
        source.Points.AddRange([
            new TinSurfacePoint(1, 100, 200, 7),
            new TinSurfacePoint(2, 110, 200, 8),
            new TinSurfacePoint(3, 100, 210, 9)]);
        source.Triangles.Add(new TinSurfaceTriangle(1, 2, 3));

        string xml = LandXmlCodec.Write(source);

        Assert.Contains("linearUnit=\"USSurveyFoot\"", xml);
        Assert.Contains("areaUnit=\"squareFoot\"", xml);
        Assert.Contains(">200 100 7<", xml);
    }

    [Fact]
    public void ReadAll_MultipleSurfaces_ReturnsEverySurfaceWithoutWholeDocumentSelection()
    {
        const string xml = """
            <LandXML xmlns="http://www.landxml.org/schema/LandXML-1.2" version="1.2">
              <Units><Metric linearUnit="meter" /></Units>
              <Surfaces>
                <Surface name="A"><Definition surfType="TIN"><Pnts><P id="1">0 0 0</P><P id="2">0 1 0</P><P id="3">1 0 0</P></Pnts><Faces><F>1 2 3</F></Faces></Definition></Surface>
                <Surface name="B"><Definition surfType="TIN"><Pnts><P id="4">0 0 1</P><P id="5">0 1 1</P><P id="6">1 0 1</P></Pnts><Faces><F>4 5 6</F></Faces></Definition></Surface>
              </Surfaces>
            </LandXML>
            """;

        IReadOnlyList<TinSurfaceData> result = LandXmlCodec.ReadAll(xml);

        Assert.Equal(2, result.Count);
        Assert.Equal(["A", "B"], result.Select(surface => surface.Name));
        Assert.Throws<FormatException>(() => LandXmlCodec.Read(xml));
    }

    [Fact]
    public void Read_InvisibleFaces_AreLeftOutAndCounted()
    {
        const string xml = """
            <LandXML xmlns="http://www.landxml.org/schema/LandXML-1.2" version="1.2">
              <Units><Metric linearUnit="meter" /></Units>
              <Surfaces><Surface name="Road"><Definition surfType="TIN">
                <Pnts><P id="1">0 0 0</P><P id="2">0 1 0</P><P id="3">1 0 0</P><P id="4">1 1 0</P></Pnts>
                <Faces><F n="0 2 0">1 2 3</F><F i="1" n="1 0 0">2 4 3</F></Faces>
              </Definition></Surface></Surfaces>
            </LandXML>
            """;

        TinSurfaceData result = LandXmlCodec.Read(xml);

        Assert.Equal([new TinSurfaceTriangle(1, 2, 3)], result.Triangles);
        Assert.Equal(1, result.HiddenTriangleCount);
    }

    [Fact]
    public void Read_SourceData_ReadsBreaklinesBoundariesAndContoursInCartesianOrder()
    {
        const string xml = """
            <LandXML xmlns="http://www.landxml.org/schema/LandXML-1.2" version="1.2">
              <Units><Metric linearUnit="meter" /></Units>
              <Surfaces><Surface name="Road">
                <SourceData>
                  <Boundaries>
                    <Boundary bndType="outer" edgeTrim="true"><PntList3D>0 0 1 0 10 2 10 10 3</PntList3D></Boundary>
                  </Boundaries>
                  <Breaklines>
                    <Breakline brkType="standard" desc="3D linjur"><PntList3D>200 100 7 210 100 8</PntList3D>
                      <Feature code="BreakLine"><Property label="weedDistance" value="0" /></Feature>
                    </Breakline>
                    <Breakline brkType="wall"><PntList3D>1 2</PntList3D></Breakline>
                  </Breaklines>
                  <Contours>
                    <Contour elev="12.5"><PntList2D>0 0 0 5</PntList2D></Contour>
                  </Contours>
                </SourceData>
                <Definition surfType="TIN">
                  <Pnts><P id="1">0 0 0</P><P id="2">0 1 0</P><P id="3">1 0 0</P></Pnts>
                  <Faces><F>1 2 3</F></Faces>
                </Definition>
              </Surface></Surfaces>
            </LandXML>
            """;

        TinSurfaceData result = LandXmlCodec.Read(xml);

        TinSurfaceSourceLine breakline = Assert.Single(result.Breaklines); // the malformed one is skipped
        Assert.Equal("standard", breakline.Kind);
        Assert.Equal("3D linjur", breakline.Description);
        Assert.Equal([new TinSurfaceVertex(100, 200, 7), new TinSurfaceVertex(100, 210, 8)], breakline.Vertices);

        TinSurfaceSourceLine boundary = Assert.Single(result.Boundaries);
        Assert.Equal("outer", boundary.Kind);
        Assert.Equal(new TinSurfaceVertex(10, 0, 2), boundary.Vertices[1]);

        TinSurfaceSourceLine contour = Assert.Single(result.Contours);
        Assert.True(contour.HasElevation);
        Assert.Equal([new TinSurfaceVertex(0, 0, 12.5), new TinSurfaceVertex(5, 0, 12.5)], contour.Vertices);
    }

    [Theory]
    [InlineData("<P id=\"1\">0 0 0</P><P id=\"1\">0 1 0</P><P id=\"3\">1 0 0</P>", "<F>1 1 3</F>")]
    [InlineData("<P id=\"1\">0 0 0</P><P id=\"2\">0 1 0</P><P id=\"3\">1 0 0</P>", "<F>1 2 99</F>")]
    public void Read_InvalidIdsOrFaceReferences_Throws(string points, string faces)
    {
        string xml = $"<LandXML><Units><Metric linearUnit=\"meter\" /></Units><Surfaces><Surface><Definition><Pnts>{points}</Pnts><Faces>{faces}</Faces></Definition></Surface></Surfaces></LandXML>";

        Assert.Throws<FormatException>(() => LandXmlCodec.Read(xml));
    }
}
