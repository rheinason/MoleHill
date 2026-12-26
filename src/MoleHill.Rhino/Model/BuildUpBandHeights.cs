namespace MoleHill.Rhino.Model;

/// <summary>Heights for a build-up's layers drawn as one small column, to scale as far as they stay visible.</summary>
internal static class BuildUpBandHeights
{
    /// <summary>
    /// Shares <paramref name="total"/> between the layers by thickness, giving any layer that would be
    /// thinner than <paramref name="minimum"/> that much and scaling the rest. A layer without thickness
    /// gets nothing. The heights always add up to the total when any layer has a thickness.
    /// </summary>
    public static IReadOnlyList<float> Fit(IReadOnlyList<double> thicknesses, float total, float minimum)
    {
        var heights = new float[thicknesses.Count];
        List<int> open = Enumerable.Range(0, thicknesses.Count).Where(index => thicknesses[index] > 0.0).ToList();
        if (open.Count == 0 || total <= 0)
            return heights;

        minimum = Math.Min(minimum, total / open.Count);
        double remaining = total;
        while (true)
        {
            double sum = open.Sum(index => thicknesses[index]);
            List<int> thin = open.Where(index => remaining * thicknesses[index] / sum < minimum).ToList();
            if (thin.Count == 0 || thin.Count == open.Count)
            {
                foreach (int index in open)
                    heights[index] = (float)(remaining * thicknesses[index] / sum);
                return heights;
            }

            foreach (int index in thin)
            {
                heights[index] = minimum;
                remaining -= minimum;
                open.Remove(index);
            }
        }
    }
}
