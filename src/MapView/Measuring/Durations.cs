using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenSettlers.MapView.Measuring;

/// <summary>How long something took each time it happened, in milliseconds.</summary>
public sealed class Durations
{
    readonly List<double> _taken = [];

    /// <summary>How often it happened.</summary>
    public int Count => _taken.Count;

    /// <summary>The longest time, 0 where it never happened.</summary>
    public double Longest => _taken.Count == 0 ? 0 : _taken.Max();

    /// <summary>Adds one time.</summary>
    public void Add(double milliseconds) => _taken.Add(milliseconds);

    /// <summary>The count, the average, the median, the time 99 in 100 stay within, and the longest, as the measurement writes them.</summary>
    public override string ToString()
    {
        if (_taken.Count == 0)
        {
            return "none";
        }

        var sorted = _taken.Order().ToList();

        // The smallest time that the share of all times does not exceed.
        double Within(double share) => sorted[(int)System.Math.Ceiling(sorted.Count * share) - 1];

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{sorted.Count} times, average {sorted.Average():F1} ms, median {Within(0.5):F1} ms, 99 in 100 within {Within(0.99):F1} ms, longest {sorted[^1]:F1} ms"
        );
    }
}
