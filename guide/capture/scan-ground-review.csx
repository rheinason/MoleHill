// Run in a disposable Rhino MCP slot with a metre document, then call _mhScanToTerrain.
var mesh = new Rhino.Geometry.Mesh();
for (int y = 0; y <= 80; y++)
{
    for (int x = 0; x <= 80; x++)
    {
        double z = .04 * y + (x >= 44 ? 1.4 : 0) + (x > 12 && x < 31 && y > 15 && y < 34 ? 5 : 0);
        mesh.Vertices.Add(x * .5, y * .5, z);
        if (x == 0 || y == 0) continue;
        int a = y * 81 + x;
        mesh.Faces.AddFace(a - 82, a - 81, a);
        mesh.Faces.AddFace(a - 82, a, a - 1);
    }
}
mesh.Normals.ComputeNormals();
var id = __rhino_doc__.Objects.AddMesh(mesh, new Rhino.DocObjects.ObjectAttributes { Name = "Harbour test" });
__rhino_doc__.Objects.Select(id);
__rhino_doc__.Views.ActiveView.ActiveViewport.ZoomExtents();
__rhino_doc__.Views.Redraw();
