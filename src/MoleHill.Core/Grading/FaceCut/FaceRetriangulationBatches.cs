using MoleHill.Core.Engine;
using TriangleNet.Meshing;

namespace MoleHill.Core.Grading;

/// <summary>
/// Re-triangulates cut faces in parallel, a batch at a time, for whoever then emits them one by one. A face's
/// own triangulation depends only on its own cuts, so the workers may take them in any order; numbering the
/// new vertices does not, so <see cref="Next"/> hands the results back in the order asked for and the caller
/// emits serially. The output therefore does not depend on how the work was divided.
/// </summary>
/// <typeparam name="T">One face's re-triangulation, in local point indices.</typeparam>
internal sealed class FaceRetriangulationBatches<T>
{
    /// <summary>
    /// Faces re-triangulated ahead of emission in one go. Bounds what the workers' results hold at a time: a
    /// cut can touch most of a terrain of millions of faces.
    /// </summary>
    private const int BatchSize = 4096;

    /// <summary>Below this many faces the workers cost more to start than they save.</summary>
    private const int ParallelThreshold = 32;

    private readonly int _count;
    private readonly Func<int, GenericMesher, T> _triangulate;
    private readonly CancellationProbe _cancellation;
    private readonly T[] _results;
    private int _next;

    /// <param name="count">How many faces there are to re-triangulate.</param>
    /// <param name="triangulate">
    /// Re-triangulates face number <c>i</c> of them with the worker's own mesher. Runs on several threads at
    /// once, so it may only read what the faces share.
    /// </param>
    /// <param name="cancellation">Watched between faces.</param>
    public FaceRetriangulationBatches(int count, Func<int, GenericMesher, T> triangulate, CancellationProbe cancellation)
    {
        _count = count;
        _triangulate = triangulate;
        _cancellation = cancellation;
        _results = new T[Math.Min(count, BatchSize)];
    }

    /// <summary>The next face's result, in order.</summary>
    public T Next()
    {
        int offset = _next % BatchSize;
        if (offset == 0)
            FillBatch(_next);

        _next++;
        return _results[offset];
    }

    private void FillBatch(int start)
    {
        int count = Math.Min(BatchSize, _count - start);
        if (count < ParallelThreshold)
        {
            GenericMesher mesher = TriangulationHelper.CreateOwnMesher();
            for (int i = 0; i < count; i++)
                _results[i] = _triangulate(start + i, mesher);
            return;
        }

        try
        {
            System.Threading.Tasks.Parallel.For(
                0,
                count,
                () => (Mesher: TriangulationHelper.CreateOwnMesher(), Cancellation: _cancellation.Fork(CancellationProbe.ParallelWorkerInterval)),
                (i, _, worker) =>
                {
                    worker.Cancellation.ThrowIfCancelledOften();
                    _results[i] = _triangulate(start + i, worker.Mesher);
                    return worker;
                },
                static _ => { });
        }
        catch (AggregateException aggregate) when (
            aggregate.Flatten().InnerExceptions.All(static inner => inner is OperationCanceledException))
        {
            // Parallel.For wraps a worker's exception. Cancellation reaches the host as itself, a real failure as one.
            throw new OperationCanceledException("Cancelled.");
        }
    }
}
