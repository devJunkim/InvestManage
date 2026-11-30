namespace InvestManage.Wpf.ViewModels;

public static class ChartLineSampler
{
    public static IReadOnlyList<ChartValue> Reduce(IReadOnlyList<ChartValue> points, int maxBuckets = 150)
    {
        if (points.Count <= maxBuckets * 4) return points;
        var bucketSize = (int)Math.Ceiling(points.Count / (double)maxBuckets);
        var selected = new List<ChartValue>(maxBuckets * 6);
        for (var start = 0; start < points.Count; start += bucketSize)
        {
            var end = Math.Min(start + bucketSize, points.Count);
            var indices = new HashSet<int> { start, end - 1 };
            int? min = null, max = null, firstGap = null, lastGap = null;
            for (var index = start; index < end; index++)
            {
                var value = points[index].Value;
                if (!value.HasValue)
                {
                    firstGap ??= index;
                    lastGap = index;
                    continue;
                }
                if (min is null || value < points[min.Value].Value) min = index;
                if (max is null || value > points[max.Value].Value) max = index;
            }
            foreach (var index in new[] { min, max, firstGap, lastGap })
                if (index.HasValue) indices.Add(index.Value);
            foreach (var index in indices.Order()) selected.Add(points[index]);
        }
        return selected;
    }
}
