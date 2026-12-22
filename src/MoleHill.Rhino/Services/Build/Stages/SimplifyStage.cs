using MoleHill.Core.Engine;
using MoleHill.Core.Processing;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using MoleHill.Shared;
using RhinoMesh = Rhino.Geometry.Mesh;

namespace MoleHill.Rhino.Services;

// Certified surface-simplification stage; reusable mesh/constraint matching lives in Core.
internal static class SimplifyStage
{
    internal static void Run(ModifierBuildContext c)
    {
        var simplify = (SimplifyModifierDefinition)c.Modifier;
        RhinoMesh? input = c.CurrentMesh;
        List<MoleHill.Core.Engine.ConstraintPolyline> effectiveConstraints =
            KeptLines(c.Build);
        c.CurrentMesh = TerrainBuildService.ExecuteCachedMeshStage(
            c.Build,
            c.RuntimeCache,
            c.StageKey,
            "Simplify",
            ComputeSimplifyStageFingerprint(c.Snapshot, c.Terrain, simplify, c.CurrentMeshFingerprint, effectiveConstraints),
            () => input == null ? TerrainBuildService.WarnMissingMesh(c.Build, simplify.Label) : ApplySimplify(c.Snapshot, c.Terrain, input, simplify, c.Build, c.ShouldCancel),
            result => TerrainBuildService.DescribeModifierMeshResult(simplify.Label, result),
            out ulong fingerprint,
            c.ShouldCancel);
        c.CurrentMeshFingerprint = fingerprint;
    }

    /// <summary>Breaklines, graded edges and contours; not the working lines Grade Path plans with.</summary>
    private static List<ConstraintPolyline> KeptLines(TerrainBuildResult build) =>
        TerrainBuildService.CombineConstraints(
            build.PersistentHardConstraints,
            build.PersistentElevationConstraints.Where(static line => !line.IsPlanningLine).ToArray());

    private static RhinoMesh ApplySimplify(
        TerrainBuildSnapshot snapshot,
        TerrainDefinition terrain,
        RhinoMesh mesh,
        SimplifyModifierDefinition modifier,
        TerrainBuildResult build,
        Func<bool>? shouldCancel)
    {
        if (!RhinoGeometryConversions.TryExtractMeshData(mesh, out double[] vertices, out _, out int[] faces, out _, out string? extractionError))
        {
            build.Diagnostics.Add(extractionError ?? "Could not extract mesh data for simplification.");
            return mesh;
        }

        TerrainTolerancePolicy.Profile profile = TerrainBuildService.GetToleranceProfile(snapshot, terrain);
        double numericalTolerance = profile.RemeshConstraintTolerance;
        List<ConstraintPolyline> effectiveConstraints =
            KeptLines(build);
        double lineTolerance = Math.Min(numericalTolerance, snapshot.ModelAbsoluteTolerance) * 0.5;
        int[] requiredSegments = SurfaceConstraintEdgeResolver.ResolveEach(
            vertices, faces, effectiveConstraints, numericalTolerance, out bool[] resolved);
        // The hard ones come first: drawn breaklines and graded edges. The rest are contours, not worth a message.
        int breaklineCount = TerrainBuildService.CombineConstraints(build.PersistentHardConstraints, Array.Empty<ConstraintPolyline>()).Count;
        int partlyGone = resolved.Take(breaklineCount).Count(kept => !kept);
        if (partlyGone > 0)
        {
            build.Diagnostics.Add(
                $"{modifier.Label}: {partlyGone:N0} breakline(s) no longer lie fully on the terrain, usually because " +
                "another card, such as Smooth, moved or cut them. Only the parts still on it are kept as edges.");
        }

        SurfaceSimplifier.Options simplifyOptions;
        switch (modifier.Mode)
        {
            case SimplifyModifierDefinition.MaximumDeviationMode:
                simplifyOptions = new SurfaceSimplifier.Options
                {
                    Mode = SurfaceSimplifier.SimplificationMode.MaximumDeviation,
                    MaximumDeviation = modifier.MaximumDeviation,
                    NumericalTolerance = numericalTolerance,
                    LineTolerance = lineTolerance,
                    ShouldCancel = shouldCancel
                };
                break;
            case SimplifyModifierDefinition.TargetVertexCountMode:
                simplifyOptions = new SurfaceSimplifier.Options
                {
                    Mode = SurfaceSimplifier.SimplificationMode.TargetVertexCount,
                    TargetVertexCount = modifier.TargetVertexCount,
                    NumericalTolerance = numericalTolerance,
                    LineTolerance = lineTolerance,
                    ShouldCancel = shouldCancel
                };
                break;
            case SimplifyModifierDefinition.RetainPercentageMode:
                int percentageUsedVertexCount = CountUsedVertices(vertices.Length / 3, faces);
                if (!TryResolvePercentageTarget(
                    percentageUsedVertexCount, modifier.RetainPercentage,
                    out int percentageTarget, out string? percentageFailure))
                {
                    build.Diagnostics.Add($"{modifier.Label}: {percentageFailure} Incoming mesh kept.");
                    return mesh;
                }
                simplifyOptions = new SurfaceSimplifier.Options
                {
                    Mode = SurfaceSimplifier.SimplificationMode.TargetVertexCount,
                    TargetVertexCount = percentageTarget,
                    NumericalTolerance = numericalTolerance,
                    LineTolerance = lineTolerance,
                    ShouldCancel = shouldCancel
                };
                break;
            default:
                build.Diagnostics.Add($"{modifier.Label}: Unknown simplification mode '{modifier.Mode}'. Incoming mesh kept.");
                return mesh;
        }

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, requiredSegments, simplifyOptions);
        build.Diagnostics.Add(
            $"{modifier.Label}: {result.Diagnostic} " +
            $"Faces {result.InputFaceCount:N0} -> {result.OutputFaceCount:N0}; " +
            $"protected vertices {result.ProtectedVertexCount:N0}; rounds {result.Rounds:N0}; termination {result.Termination}.");

        return result.Reduced
            ? TerrainBuildService.BuildMeshFromArrays(result.Vertices, result.Faces)
            : mesh;
    }

    private static int CountUsedVertices(int vertexCount, int[] faces)
    {
        var used = new bool[vertexCount];
        int count = 0;
        foreach (int vertex in faces)
        {
            if (used[vertex])
                continue;
            used[vertex] = true;
            count++;
        }
        return count;
    }

    internal static bool TryResolvePercentageTarget(
        int usedVertexCount,
        double retainPercentage,
        out int targetVertexCount,
        out string? failure)
    {
        targetVertexCount = 0;
        failure = null;
        if (usedVertexCount < 0)
        {
            failure = "Used vertex count cannot be negative.";
            return false;
        }
        if (!double.IsFinite(retainPercentage) || retainPercentage < 0.0 || retainPercentage > 100.0)
        {
            failure = "Keep % must be between 0 and 100.";
            return false;
        }

        targetVertexCount = (int)Math.Floor(usedVertexCount * retainPercentage / 100.0);
        return true;
    }

    private static ulong ComputeSimplifyStageFingerprint(
        TerrainBuildSnapshot snapshot,
        TerrainDefinition terrain,
        SimplifyModifierDefinition modifier,
        ulong upstreamFingerprint,
        IReadOnlyList<ConstraintPolyline> effectiveConstraints)
    {
        var builder = new FingerprintBuilder();
        builder.Add("SurfaceSimplifierV3");
        builder.Add(TerrainBuildService.ComputeModifierStageFingerprint(snapshot, terrain, modifier, upstreamFingerprint));
        builder.Add(TerrainBuildService.ComputeConstraintsFingerprint(effectiveConstraints));
        return builder.ToUInt64();
    }
}
