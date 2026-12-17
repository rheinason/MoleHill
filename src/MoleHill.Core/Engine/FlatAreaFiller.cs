using System.Diagnostics;
using MoleHill.Core.Geometry;

namespace MoleHill.Core.Engine;

/// <summary>
/// Removes the flat triangles a contour TIN leaves inside tight contour bends ("lobes"), at summits and
/// in pits, by inserting points on the lobe's skeleton (medial axis) with estimated heights.
///
/// <para>The method follows Thibault &amp; Gold (2000) and Dakowicz &amp; Gold (2002): in a Delaunay
/// triangulation of well-sampled contours, every triangle edge joining two vertices of the same contour
/// inside a lobe crosses the lobe's skeleton, and it crosses it at the edge's midpoint (the dual Voronoi
/// edge lies on the perpendicular bisector). So the skeleton points are the midpoints of those flat edges,
/// and splitting every one of them guarantees no triangle keeps three vertices at one height.</para>
///
/// <para>Heights, per connected flat region:</para>
/// <list type="bullet">
/// <item>Valley length, when the region has a head (a tip triangle closed by two contour edges) and a
/// mouth (an edge opening onto a triangle reaching the next contour): height rises linearly with
/// distance along the skeleton from the head to the mouth.</item>
/// <item>Equal side slope, when there is a mouth but no head: height is proportional to the
/// half-width of the lobe, calibrated at the mouth.</item>
/// <item>Summit or pit (no mouth): the slope of the triangles just outside the closed contour sets
/// the side slope, the direction is away from them, and the rise is capped below one contour interval.</item>
/// </list>
///
/// <para>Cost is proportional to the flat area, not the terrain: no re-triangulation, one pass over the
/// faces to find flat ones and their neighbours, then local edge splits (red-green patterns). Contour
/// edges (the constraint edges supplied by the caller) are never split, so contours stay exact.</para>
/// </summary>
public static class FlatAreaFiller
{
    public sealed class Result
    {
        public double[] Vertices { get; }
        public int VertexCount { get; }
        public int[] Faces { get; }
        public int FaceCount { get; }
        public int[] SourceIds { get; }
        public int FlatFaceCount { get; }
        public int AddedVertexCount { get; }
        public int RegionCount { get; }
        public int UnresolvedFlatFaceCount { get; }

        internal Result(double[] vertices, int vertexCount, int[] faces, int faceCount, int[] sourceIds,
            int flatFaceCount, int addedVertexCount, int regionCount, int unresolvedFlatFaceCount)
        {
            Vertices = vertices;
            VertexCount = vertexCount;
            Faces = faces;
            FaceCount = faceCount;
            SourceIds = sourceIds;
            FlatFaceCount = flatFaceCount;
            AddedVertexCount = addedVertexCount;
            RegionCount = regionCount;
            UnresolvedFlatFaceCount = unresolvedFlatFaceCount;
        }
    }

    /// <summary>Fraction of the gap to the next contour a filled point may reach.</summary>
    private const double MaxFractionOfInterval = 0.9;

    /// <summary>
    /// Fills flat areas of a TIN. Returns null when there is nothing to change (no flat triangle, or none
    /// that could be resolved).
    /// </summary>
    /// <param name="vertices">Flat XYZ.</param>
    /// <param name="faces">Triangle indices.</param>
    /// <param name="sourceIds">Per-vertex source ids, copied through; added vertices get -1. May be null.</param>
    /// <param name="visitConstraintEdges">Given a mask of the vertices that touch a flat triangle, calls the
    /// visitor with every constraint edge (contour, breakline) among them; those edges are never split.
    /// Returns false when constraints are unknown, in which case nothing is filled.</param>
    /// <param name="zTolerance">Height difference under which three vertices count as one level.</param>
    public static Result? Fill(
        double[] vertices,
        int vertexCount,
        int[] faces,
        int faceCount,
        int[]? sourceIds,
        Func<bool[], Action<int, int>, bool> visitConstraintEdges,
        double zTolerance)
    {
        // --- 1. Flat faces ---------------------------------------------------------------------------
        var flatLocal = new int[faceCount];
        ForRanges(faceCount, (from, to) =>
        {
            for (int f = from; f < to; f++)
            {
                double z0 = vertices[faces[f * 3] * 3 + 2];
                double z1 = vertices[faces[f * 3 + 1] * 3 + 2];
                double z2 = vertices[faces[f * 3 + 2] * 3 + 2];
                double lo = Math.Min(z0, Math.Min(z1, z2));
                double hi = Math.Max(z0, Math.Max(z1, z2));
                flatLocal[f] = hi - lo <= zTolerance ? 0 : -1;
            }
        });
        int flatCount = 0;
        for (int f = 0; f < faceCount; f++)
        {
            if (flatLocal[f] == 0)
                flatLocal[f] = flatCount++;
        }

        if (flatCount == 0)
            return null;

        var flatFaces = new int[flatCount];
        var onFlat = new bool[vertexCount];
        for (int f = 0; f < faceCount; f++)
        {
            int local = flatLocal[f];
            if (local < 0)
                continue;
            flatFaces[local] = f;
            onFlat[faces[f * 3]] = true;
            onFlat[faces[f * 3 + 1]] = true;
            onFlat[faces[f * 3 + 2]] = true;
        }


        // --- 2. Edges of flat faces and the faces on both sides --------------------------------------
        var flatFaceSlots = new int[flatCount * 3];

        // Flat faces around each vertex (CSR). Every edge lookup below is a scan of one vertex's few flat
        // faces instead of a hash of the edge: a lobe vertex touches a handful of them.
        var vertexStart = new int[vertexCount + 1];
        for (int local = 0; local < flatCount; local++)
        {
            int f = flatFaces[local];
            vertexStart[faces[f * 3] + 1]++;
            vertexStart[faces[f * 3 + 1] + 1]++;
            vertexStart[faces[f * 3 + 2] + 1]++;
        }
        for (int v = 0; v < vertexCount; v++)
            vertexStart[v + 1] += vertexStart[v];
        var vertexFlatFaces = new int[vertexStart[vertexCount]];
        {
            var cursor = new int[vertexCount];
            for (int local = 0; local < flatCount; local++)
            {
                int f = flatFaces[local];
                for (int k = 0; k < 3; k++)
                {
                    int v = faces[f * 3 + k];
                    vertexFlatFaces[vertexStart[v] + cursor[v]++] = local;
                }
            }
        }

        // The slot of edge (a, b) if a flat face has it, else -1. Reads flatFaceSlots, so only valid for
        // faces whose slots are assigned.
        int FindSlot(int a, int b)
        {
            for (int i = vertexStart[a]; i < vertexStart[a + 1]; i++)
            {
                int local = vertexFlatFaces[i];
                int k = LocalEdge(faces, flatFaces[local], a, b);
                if (k >= 0)
                    return flatFaceSlots[local * 3 + k];
            }
            return -1;
        }

        var slotA = new List<int>(flatCount * 2);
        var slotB = new List<int>(flatCount * 2);
        var slotFace0 = new List<int>(flatCount * 2);
        var slotFace1 = new List<int>(flatCount * 2);
        for (int local = 0; local < flatCount; local++)
        {
            int f = flatFaces[local];
            for (int k = 0; k < 3; k++)
            {
                int a = faces[f * 3 + k];
                int b = faces[f * 3 + (k + 1) % 3];
                // An earlier flat face across this edge already owns its slot.
                int slot = -1;
                for (int i = vertexStart[a]; i < vertexStart[a + 1]; i++)
                {
                    int other = vertexFlatFaces[i];
                    if (other >= local)
                        continue;
                    int ko = LocalEdge(faces, flatFaces[other], a, b);
                    if (ko >= 0)
                    {
                        slot = flatFaceSlots[other * 3 + ko];
                        slotFace1[slot] = f;
                        break;
                    }
                }

                if (slot < 0)
                {
                    slot = slotA.Count;
                    slotA.Add(a);
                    slotB.Add(b);
                    slotFace0.Add(f);
                    slotFace1.Add(-1);
                }

                flatFaceSlots[local * 3 + k] = slot;
            }
        }

        var slotIsConstraint = new bool[slotA.Count];
        bool constraintsKnown = visitConstraintEdges(onFlat, (a, b) =>
        {
            int slot = FindSlot(a, b);
            if (slot >= 0)
                slotIsConstraint[slot] = true;
        });
        if (!constraintsKnown)
            return null;
        // Non-flat faces sharing an edge with a flat one: a mouth (non-constraint) or the outside of a
        // contour (constraint). A non-flat face has at most one flat edge.
        // Each slot already has a flat face, so at most one non-flat face can claim it: the parallel
        // writes to slotFace1 never collide, and the vertex CSR is only read.
        int[] slotFace1Array = slotFace1.ToArray();
        var neighbourChunks = new List<(int Face, int LocalEdge, int Slot)>?[ChunkCount(faceCount)];
        ForRanges(faceCount, (from, to) =>
        {
            List<(int, int, int)>? found = null;
            for (int f = from; f < to; f++)
            {
                if (flatLocal[f] >= 0)
                    continue;
                int i0 = faces[f * 3], i1 = faces[f * 3 + 1], i2 = faces[f * 3 + 2];
                int onCount = (onFlat[i0] ? 1 : 0) + (onFlat[i1] ? 1 : 0) + (onFlat[i2] ? 1 : 0);
                if (onCount < 2)
                    continue;
                for (int k = 0; k < 3; k++)
                {
                    int a = faces[f * 3 + k];
                    int b = faces[f * 3 + (k + 1) % 3];
                    if (!onFlat[a] || !onFlat[b])
                        continue;
                    int slot = FindSlot(a, b);
                    if (slot < 0)
                        continue;
                    if (slotFace1Array[slot] < 0)
                        slotFace1Array[slot] = f;
                    (found ??= new List<(int, int, int)>()).Add((f, k, slot));
                }
            }

            neighbourChunks[from / ChunkSize] = found;
        });
        var neighbourFace = new List<int>();
        var neighbourLocalEdge = new List<int>();
        var neighbourSlot = new List<int>();
        foreach (var chunk in neighbourChunks)
        {
            if (chunk == null)
                continue;
            foreach (var (f, k, slot) in chunk)
            {
                neighbourFace.Add(f);
                neighbourLocalEdge.Add(k);
                neighbourSlot.Add(slot);
            }
        }

        for (int i = 0; i < slotFace1Array.Length; i++)
            slotFace1[i] = slotFace1Array[i];

        int slotCount = slotA.Count;

        // --- 3. Skeleton nodes: interior, non-constraint edges of flat faces --------------------------
        var nodeOfSlot = new int[slotCount];
        var nodeSlot = new List<int>();
        for (int s = 0; s < slotCount; s++)
        {
            bool split = slotFace1[s] >= 0 && !slotIsConstraint[s];
            nodeOfSlot[s] = split ? nodeSlot.Count : -1;
            if (split)
                nodeSlot.Add(s);
        }

        int nodeCount = nodeSlot.Count;
        if (nodeCount == 0)
            return null;

        var midX = new double[nodeCount];
        var midY = new double[nodeCount];
        var halfWidth = new double[nodeCount];
        var levelZ = new double[nodeCount];
        var exitZ = new double[nodeCount];   // height of the mouth point; NaN when not a mouth
        var nextZ = new double[nodeCount];   // next contour across the mouth; NaN when not a mouth
        for (int n = 0; n < nodeCount; n++)
        {
            int s = nodeSlot[n];
            int a = slotA[s], b = slotB[s];
            double ax = vertices[a * 3], ay = vertices[a * 3 + 1];
            double bx = vertices[b * 3], by = vertices[b * 3 + 1];
            midX[n] = (ax + bx) * 0.5;
            midY[n] = (ay + by) * 0.5;
            halfWidth[n] = 0.5 * Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
            levelZ[n] = (vertices[a * 3 + 2] + vertices[b * 3 + 2]) * 0.5;
            exitZ[n] = double.NaN;
            nextZ[n] = double.NaN;

            int other = flatLocal[slotFace0[s]] < 0 ? slotFace0[s]
                : flatLocal[slotFace1[s]] < 0 ? slotFace1[s] : -1;
            if (other < 0)
                continue;
            int apex = ThirdVertex(faces, other, a, b);
            double zn = vertices[apex * 3 + 2];
            double dApex = Distance(midX[n], midY[n], vertices[apex * 3], vertices[apex * 3 + 1]);
            double h = halfWidth[n];
            nextZ[n] = zn;
            exitZ[n] = h + dApex > 0 ? levelZ[n] + (zn - levelZ[n]) * h / (h + dApex) : levelZ[n];
        }

        // --- 4. Regions (connected flat faces through skeleton nodes) -------------------------------
        var faceRegion = new int[flatCount];
        Array.Fill(faceRegion, -1);
        var nodeRegion = new int[nodeCount];
        Array.Fill(nodeRegion, -1);
        int regionCount = 0;
        var stack = new Stack<int>();
        for (int start = 0; start < flatCount; start++)
        {
            if (faceRegion[start] >= 0)
                continue;
            int region = regionCount++;
            faceRegion[start] = region;
            stack.Push(start);
            while (stack.Count > 0)
            {
                int local = stack.Pop();
                for (int k = 0; k < 3; k++)
                {
                    int s = flatFaceSlots[local * 3 + k];
                    int n = nodeOfSlot[s];
                    if (n < 0)
                        continue;
                    nodeRegion[n] = region;
                    int across = slotFace0[s] == flatFaces[local] ? slotFace1[s] : slotFace0[s];
                    int acrossLocal = across >= 0 ? flatLocal[across] : -1;
                    if (acrossLocal >= 0 && faceRegion[acrossLocal] < 0)
                    {
                        faceRegion[acrossLocal] = region;
                        stack.Push(acrossLocal);
                    }
                }
            }
        }

        // --- 5. Distances along the skeleton: from heads, and from mouths --------------------------
        var distHead = new double[nodeCount];
        var distMouth = new double[nodeCount];
        var mouthOf = new int[nodeCount];
        Array.Fill(distHead, double.PositiveInfinity);
        Array.Fill(distMouth, double.PositiveInfinity);
        Array.Fill(mouthOf, -1);
        var regionHasHead = new bool[regionCount];
        var regionHasMouth = new bool[regionCount];
        var regionOnBorder = new bool[regionCount];
        for (int s = 0; s < slotCount; s++)
        {
            if (slotFace1[s] < 0)
                regionOnBorder[faceRegion[flatLocal[slotFace0[s]]]] = true;
        }

        for (int local = 0; local < flatCount; local++)
        {
            int f = flatFaces[local];
            int only = -1, nodesHere = 0;
            for (int k = 0; k < 3; k++)
            {
                int n = nodeOfSlot[flatFaceSlots[local * 3 + k]];
                if (n >= 0)
                {
                    only = n;
                    nodesHere++;
                }
            }

            if (nodesHere != 1)
                continue;

            // A head: a triangle closed on two sides by contour (or border) edges. The valley starts at
            // its apex, the vertex opposite the one skeleton edge.
            int s = nodeSlot[only];
            int apex = ThirdVertex(faces, f, slotA[s], slotB[s]);
            double d = Distance(midX[only], midY[only], vertices[apex * 3], vertices[apex * 3 + 1]);
            if (d < distHead[only])
                distHead[only] = d;

            regionHasHead[faceRegion[local]] = true;
        }

        for (int n = 0; n < nodeCount; n++)
        {
            if (double.IsNaN(exitZ[n]))
                continue;
            distMouth[n] = 0;
            mouthOf[n] = n;
            if (nodeRegion[n] >= 0)
                regionHasMouth[nodeRegion[n]] = true;
        }

        // Regions are small (a lobe is a handful of skeleton nodes) and independent: run the two
        // multi-source shortest-path passes per region, in parallel, each on its own small queue.
        var regionStart = new int[regionCount + 1];
        for (int n = 0; n < nodeCount; n++)
        {
            if (nodeRegion[n] >= 0)
                regionStart[nodeRegion[n] + 1]++;
        }
        for (int r = 0; r < regionCount; r++)
            regionStart[r + 1] += regionStart[r];
        var regionNodes = new int[regionStart[regionCount]];
        var fill = (int[])regionStart.Clone();
        for (int n = 0; n < nodeCount; n++)
        {
            if (nodeRegion[n] >= 0)
                regionNodes[fill[nodeRegion[n]]++] = n;
        }

        ForRanges(regionCount, (from, to) =>
        {
            var queue = new PriorityQueue<int, double>();
            for (int r = from; r < to; r++)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    double[] dist = pass == 0 ? distHead : distMouth;
                    queue.Clear();
                    for (int i = regionStart[r]; i < regionStart[r + 1]; i++)
                    {
                        int n = regionNodes[i];
                        if (!double.IsPositiveInfinity(dist[n]))
                            queue.Enqueue(n, dist[n]);
                    }

                    RunDijkstra(queue, dist, pass == 0 ? null : mouthOf);
                }
            }
        }, minChunk: 256);

        void RunDijkstra(PriorityQueue<int, double> queue, double[] dist, int[]? origin)
        {
            while (queue.TryDequeue(out int n, out double d))
            {
                if (d > dist[n])
                    continue;
                int s = nodeSlot[n];
                for (int side = 0; side < 2; side++)
                {
                    int f = side == 0 ? slotFace0[s] : slotFace1[s];
                    if (f < 0 || flatLocal[f] < 0)
                        continue;
                    int local = flatLocal[f];
                    for (int k = 0; k < 3; k++)
                    {
                        int m = nodeOfSlot[flatFaceSlots[local * 3 + k]];
                        if (m < 0 || m == n)
                            continue;
                        double nd = d + Distance(midX[n], midY[n], midX[m], midY[m]);
                        if (nd < dist[m])
                        {
                            dist[m] = nd;
                            if (origin != null)
                                origin[m] = origin[n];
                            queue.Enqueue(m, nd);
                        }
                    }
                }
            }
        }

        // --- 6. Summit / pit slopes from the triangles outside the closed contour -------------------
        var outsideSlopeSum = new double[regionCount];
        var outsideDzSum = new double[regionCount];
        var outsideCount = new int[regionCount];
        for (int i = 0; i < neighbourFace.Count; i++)
        {
            int s = neighbourSlot[i];
            int flatSide = flatLocal[slotFace0[s]] >= 0 ? slotFace0[s] : slotFace1[s];
            if (flatSide < 0 || flatLocal[flatSide] < 0 || nodeOfSlot[s] >= 0)
                continue; // only contour edges here; mouths were handled as nodes
            int region = faceRegion[flatLocal[flatSide]];
            if (regionHasMouth[region])
                continue;
            int f = neighbourFace[i];
            int a = slotA[s], b = slotB[s];
            int apex = ThirdVertex(faces, f, a, b);
            double zc = (vertices[a * 3 + 2] + vertices[b * 3 + 2]) * 0.5;
            double dz = vertices[apex * 3 + 2] - zc;
            double mx = (vertices[a * 3] + vertices[b * 3]) * 0.5;
            double my = (vertices[a * 3 + 1] + vertices[b * 3 + 1]) * 0.5;
            double d = Distance(mx, my, vertices[apex * 3], vertices[apex * 3 + 1]);
            if (d <= 0 || Math.Abs(dz) <= zTolerance)
                continue;
            outsideSlopeSum[region] += Math.Abs(dz) / d;
            outsideDzSum[region] += dz;
            outsideCount[region]++;
        }

        // --- 7. Heights ------------------------------------------------------------------------------
        var nodeZ = new double[nodeCount];
        for (int n = 0; n < nodeCount; n++)
        {
            int region = nodeRegion[n];
            double zc = levelZ[n];
            nodeZ[n] = double.NaN;
            if (region < 0)
                continue;

            if (regionHasMouth[region])
            {
                int mouth = mouthOf[n];
                if (mouth < 0)
                    continue;
                double zE = exitZ[mouth];
                double zN = nextZ[mouth];
                double z;
                if (regionHasHead[region] && !double.IsInfinity(distHead[n]))
                {
                    double dH = distHead[n], dM = distMouth[n];
                    z = dH + dM > 0 ? zc + (zE - zc) * dH / (dH + dM) : zE;
                }
                else
                {
                    double hM = halfWidth[mouth];
                    z = hM > 0 ? zc + (zE - zc) * halfWidth[n] / hM : zE;
                }

                nodeZ[n] = ClampToward(z, zc, zN);
            }
            else if (outsideCount[region] > 0 && !regionOnBorder[region])
            {
                double slope = outsideSlopeSum[region] / outsideCount[region];
                double meanDz = outsideDzSum[region] / outsideCount[region];
                double interval = Math.Abs(meanDz);
                double rise = Math.Min(slope * halfWidth[n], MaxFractionOfInterval * interval);
                nodeZ[n] = zc - Math.Sign(meanDz) * rise; // away from the outside: a summit rises, a pit falls
            }
        }

        // A point whose height did not move off the level would leave its triangles flat; drop it.
        int addedCount = 0;
        var newIndex = new int[nodeCount];
        for (int n = 0; n < nodeCount; n++)
        {
            bool keep = !double.IsNaN(nodeZ[n]) && Math.Abs(nodeZ[n] - levelZ[n]) > zTolerance;
            newIndex[n] = keep ? vertexCount + addedCount++ : -1;
        }

        if (addedCount == 0)
            return null;

        // --- 8. Split faces --------------------------------------------------------------------------
        int newVertexCount = vertexCount + addedCount;
        var outVertices = new double[newVertexCount * 3];
        Array.Copy(vertices, outVertices, vertexCount * 3);
        var outSourceIds = new int[newVertexCount];
        if (sourceIds != null)
            Array.Copy(sourceIds, outSourceIds, vertexCount);
        else
            Array.Fill(outSourceIds, -1, 0, vertexCount);
        for (int n = 0; n < nodeCount; n++)
        {
            int v = newIndex[n];
            if (v < 0)
                continue;
            outVertices[v * 3] = midX[n];
            outVertices[v * 3 + 1] = midY[n];
            outVertices[v * 3 + 2] = nodeZ[n];
            outSourceIds[v] = -1;
        }

        // Split vertex per local edge of each affected face; -1 = edge not split.
        // Per affected face, a row of three split vertices (-1 = edge kept); faceRow maps face -> row.
        // flatLocal is not read past this point: reuse its storage for the face -> row map.
        int[] faceRow = flatLocal;
        Array.Fill(faceRow, -1);
        var rows = new List<int>((flatCount + neighbourFace.Count) * 3);
        int extraFaces = 0;
        int unresolved = 0;
        for (int local = 0; local < flatCount; local++)
        {
            int m0 = SplitVertex(flatFaceSlots[local * 3]);
            int m1 = SplitVertex(flatFaceSlots[local * 3 + 1]);
            int m2 = SplitVertex(flatFaceSlots[local * 3 + 2]);
            if (m0 < 0 && m1 < 0 && m2 < 0)
            {
                unresolved++;
                continue;
            }

            faceRow[flatFaces[local]] = rows.Count / 3;
            rows.Add(m0);
            rows.Add(m1);
            rows.Add(m2);
            extraFaces += (m0 >= 0 ? 1 : 0) + (m1 >= 0 ? 1 : 0) + (m2 >= 0 ? 1 : 0);
        }

        for (int i = 0; i < neighbourFace.Count; i++)
        {
            int m = SplitVertex(neighbourSlot[i]);
            if (m < 0)
                continue;
            int f = neighbourFace[i];
            if (faceRow[f] < 0)
            {
                faceRow[f] = rows.Count / 3;
                rows.Add(-1);
                rows.Add(-1);
                rows.Add(-1);
            }

            rows[faceRow[f] * 3 + neighbourLocalEdge[i]] = m;
            extraFaces++;
        }

        int SplitVertex(int slot)
        {
            int n = nodeOfSlot[slot];
            return n >= 0 ? newIndex[n] : -1;
        }

        int outFaceCount = faceCount + extraFaces;
        var facesOut = new int[outFaceCount * 3];
        int write = 0;
        int runStart = 0;
        for (int f = 0; f <= faceCount; f++)
        {
            if (f < faceCount && faceRow[f] < 0)
                continue;
            // Copy the run of untouched faces before this one in one block.
            int run = f - runStart;
            if (run > 0)
            {
                Array.Copy(faces, runStart * 3, facesOut, write, run * 3);
                write += run * 3;
            }

            runStart = f + 1;
            if (f == faceCount)
                break;
            int row = faceRow[f] * 3;
            AppendSplit(facesOut, ref write, outVertices, faces[f * 3], faces[f * 3 + 1], faces[f * 3 + 2],
                rows[row], rows[row + 1], rows[row + 2]);
        }

        Debug.Assert(write == facesOut.Length);
        return new Result(outVertices, newVertexCount, facesOut, outFaceCount, outSourceIds,
            flatCount, addedCount, regionCount, unresolved);
    }

    /// <summary>
    /// Red-green split of triangle (a, b, c) with optional midpoints on edges ab (m0), bc (m1), ca (m2).
    /// Winding is preserved.
    /// </summary>
    private static void AppendSplit(int[] output, ref int write, double[] xyz, int a, int b, int c, int m0, int m1, int m2)
    {
        int count = (m0 >= 0 ? 1 : 0) + (m1 >= 0 ? 1 : 0) + (m2 >= 0 ? 1 : 0);
        switch (count)
        {
            case 1:
                if (m0 >= 0) { Tri(output, ref write, a, m0, c); Tri(output, ref write, m0, b, c); }
                else if (m1 >= 0) { Tri(output, ref write, b, m1, a); Tri(output, ref write, m1, c, a); }
                else { Tri(output, ref write, c, m2, b); Tri(output, ref write, m2, a, b); }
                return;
            case 2:
                // Rotate so the unsplit edge is (p, q); r is the opposite corner.
                if (m0 < 0) TwoSplit(output, ref write, xyz, a, b, c, m1, m2);
                else if (m1 < 0) TwoSplit(output, ref write, xyz, b, c, a, m2, m0);
                else TwoSplit(output, ref write, xyz, c, a, b, m0, m1);
                return;
            default:
                Tri(output, ref write, a, m0, m2);
                Tri(output, ref write, m0, b, m1);
                Tri(output, ref write, m2, m1, c);
                Tri(output, ref write, m0, m1, m2);
                return;
        }
    }

    /// <summary>Triangle (p, q, r) with edge pq unsplit, qr split at s, rp split at t.</summary>
    private static void TwoSplit(int[] output, ref int write, double[] xyz, int p, int q, int r, int s, int t)
    {
        Tri(output, ref write, s, r, t);
        // Quad p, q, s, t: take the shorter diagonal.
        if (PlanDistanceSquared(xyz, p, s) <= PlanDistanceSquared(xyz, q, t))
        {
            Tri(output, ref write, p, q, s);
            Tri(output, ref write, p, s, t);
        }
        else
        {
            Tri(output, ref write, p, q, t);
            Tri(output, ref write, q, s, t);
        }
    }

    private static void Tri(int[] output, ref int write, int a, int b, int c)
    {
        output[write++] = a;
        output[write++] = b;
        output[write++] = c;
    }

    private const int ChunkSize = 65_536;

    private static int ChunkCount(int count) => (count + ChunkSize - 1) / ChunkSize;

    /// <summary>Runs <paramref name="body"/> over [0, count) in fixed chunks, in parallel when large.</summary>
    private static void ForRanges(int count, Action<int, int> body, int minChunk = ChunkSize)
    {
        int chunk = minChunk == ChunkSize ? ChunkSize : Math.Max(minChunk, count / (Environment.ProcessorCount * 4) + 1);
        int chunks = (count + chunk - 1) / chunk;
        if (chunks <= 1)
        {
            body(0, count);
            return;
        }

        Parallel.For(0, chunks, i => body(i * chunk, Math.Min(count, (i + 1) * chunk)));
    }

    private static double ClampToward(double z, double level, double next)
    {
        if (double.IsNaN(next))
            return z;
        double lo = Math.Min(level, level + MaxFractionOfInterval * (next - level));
        double hi = Math.Max(level, level + MaxFractionOfInterval * (next - level));
        return Math.Clamp(z, lo, hi);
    }

    /// <summary>Local edge index k of face f (edge v_k to v_k+1) joining a and b, or -1.</summary>
    private static int LocalEdge(int[] faces, int f, int a, int b)
    {
        int i0 = faces[f * 3], i1 = faces[f * 3 + 1], i2 = faces[f * 3 + 2];
        if ((i0 == a && i1 == b) || (i0 == b && i1 == a)) return 0;
        if ((i1 == a && i2 == b) || (i1 == b && i2 == a)) return 1;
        if ((i2 == a && i0 == b) || (i2 == b && i0 == a)) return 2;
        return -1;
    }

    private static int ThirdVertex(int[] faces, int f, int a, int b)
    {
        int i0 = faces[f * 3], i1 = faces[f * 3 + 1], i2 = faces[f * 3 + 2];
        if (i0 != a && i0 != b) return i0;
        if (i1 != a && i1 != b) return i1;
        return i2;
    }

    private static double Distance(double ax, double ay, double bx, double by) =>
        Math.Sqrt(Geometry2D.DistanceSquared(ax, ay, bx, by));

    private static double PlanDistanceSquared(double[] xyz, int a, int b) =>
        Geometry2D.DistanceSquared(xyz[a * 3], xyz[a * 3 + 1], xyz[b * 3], xyz[b * 3 + 1]);
}
