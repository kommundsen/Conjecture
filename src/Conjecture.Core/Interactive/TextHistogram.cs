// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Conjecture.Interactive;

/// <summary>Renders a histogram of numeric values as a text bar chart.</summary>
internal static class TextHistogram
{
    private const int MaxBarWidth = 30;

    /// <summary>Renders a histogram of <paramref name="values"/> as a text bar chart.</summary>
    public static string Render(IReadOnlyList<double> values, int bucketCount = 20)
    {
        if (values.Count == 0)
        {
            return string.Empty;
        }

        var min = values[0];
        var max = values[0];
        foreach (var v in values)
        {
            if (v < min)
            {
                min = v;
            }

            if (v > max)
            {
                max = v;
            }
        }

        var effectiveMax = min == max ? min + 1.0 : max;

        var counts = new int[bucketCount];
        var range = effectiveMax - min;

        foreach (var v in values)
        {
            var bucket = (int)((v - min) / range * bucketCount);
            if (bucket >= bucketCount)
            {
                bucket = bucketCount - 1;
            }

            counts[bucket]++;
        }

        var maxCount = 0;
        foreach (var c in counts)
        {
            if (c > maxCount)
            {
                maxCount = c;
            }
        }

        // Determine label width for alignment.
        var maxLabel = FormatRange(
            min + (bucketCount - 1) * range / bucketCount,
            min + bucketCount * range / bucketCount);
        var labelWidth = maxLabel.Length;

        StringBuilder sb = new();
        for (var i = 0; i < bucketCount; i++)
        {
            var bucketMin = min + i * range / bucketCount;
            var bucketMax = min + (i + 1) * range / bucketCount;
            var label = FormatRange(bucketMin, bucketMax);

            sb.Append(label.PadLeft(labelWidth));
            sb.Append(" │");

            if (counts[i] > 0 && maxCount > 0)
            {
                var barLen = (int)Math.Ceiling((double)counts[i] / maxCount * MaxBarWidth);
                sb.Append(new string('█', barLen));
            }

            sb.Append(' ');
            sb.Append(counts[i]);

            if (i < bucketCount - 1)
            {
                sb.AppendLine();
            }
        }

        return sb.ToString();
    }

    private static string FormatRange(double lo, double hi)
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "{0:F2} – {1:F2}",
            lo,
            hi);
    }
}