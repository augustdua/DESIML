    // In Assets/Scripts/Samplers.cs
using System;
using UnityEngine;

public static class Samplers
{
    public static Func<float> ExponentialSampler(float rate)
    {
        if (rate <= 0) throw new ArgumentOutOfRangeException(nameof(rate), "Rate must be positive.");

        return () => {
            // --- FIX: Ensure we never take the log of zero ---
            float u = UnityEngine.Random.value;
            while (u == 0.0f) // In the rare case u is exactly 0, re-roll.
            {
                u = UnityEngine.Random.value;
            }
            return -Mathf.Log(u) / rate;
        };
    }

    public static Func<float> NormalSampler(float mean, float stdDev)
    {
        if (stdDev < 0) throw new ArgumentOutOfRangeException(nameof(stdDev), "Standard deviation cannot be negative.");

        return () => {
            // --- FIX: Ensure we never take the log of zero ---
            float u1 = UnityEngine.Random.value;
            while (u1 == 0.0f) // Re-roll if u1 is zero to avoid Log(0)
            {
                u1 = UnityEngine.Random.value;
            }

            float u2 = UnityEngine.Random.value;

            float randStdNormal = Mathf.Sqrt(-2.0f * Mathf.Log(u1)) * Mathf.Sin(2.0f * Mathf.PI * u2);
            float randNormal = mean + stdDev * randStdNormal;
            return Mathf.Max(0f, randNormal); // Ensure non-negative time
        };
    }

    public static Func<float> ConstantSampler(float value)
    {
        if (value < 0) throw new ArgumentOutOfRangeException(nameof(value), "Constant value cannot be negative.");
        return () => value;
    }

    public static Func<float> UniformSampler(float minVal, float maxVal)
    {
        if (minVal > maxVal) throw new ArgumentOutOfRangeException(nameof(minVal), "Min value cannot be greater than Max value.");
        return () => UnityEngine.Random.Range(minVal, maxVal);
    }

    public static Func<float> WeibullSampler(float scale, float shape)
    {
        if (scale <= 0) throw new ArgumentOutOfRangeException(nameof(scale), "Scale must be positive.");
        if (shape <= 0) throw new ArgumentOutOfRangeException(nameof(shape), "Shape must be positive.");

        return () => {
            // --- FIX: Ensure we never take the log of zero ---
            float u = UnityEngine.Random.value;
            while (u == 0.0f)
            {
                u = UnityEngine.Random.value;
            }
            return scale * Mathf.Pow(-Mathf.Log(u), 1.0f / shape);
        };
    }
}