using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
#if VAUDIO_C_SDK_IMPORTED
using vaudionativewrapper;
using Color = vaudionativewrapper.Color;
using EAXReverb = vaudionativewrapper.managed.EAXReverb;

#else
using Color = vaudio.Color;
#endif

namespace VAudioUnity
{
    public static class Helpers
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Clamp(float value, float min, float max, float fallback = 0f)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) value = fallback;
            return Mathf.Clamp(value, min, max);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Clamp(int value, int min = 0)
        {
            return Mathf.Max(value, min);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Vector ToNative(Vector3 v) =>
#if VAUDIO_2D_IMPORTED
            new Vector(v.x, v.y);
#else
            new(v.x, v.y, v.z);
#endif

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Matrix ToNative(Matrix4x4 m)
        {
            return new Matrix(
                m.m00, m.m10, m.m20, m.m30,
                m.m01, m.m11, m.m21, m.m31,
                m.m02, m.m12, m.m22, m.m32,
                m.m03, m.m13, m.m23, m.m33);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Color ToNative(Color32 c)
        {
            return new Color(c.r, c.g, c.b, c.a);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Color32 ToUnity(Color c)
        {
            return new Color32(c.R, c.G, c.B, c.A);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Bounds GetWorldBounds(ref Vector3 worldCenter, ref Vector3 worldSize)
        {
            return new Bounds(worldCenter, worldSize);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static (Vector min, Vector max) ToVAudioBounds(Bounds bounds)
        {
            return (new Vector(bounds.min.x, bounds.min.y, bounds.min.z),
                new Vector(bounds.max.x, bounds.max.y, bounds.max.z));
        }

        public static void ApplyReverb(ref AudioReverbFilter filter, ref EAXReverb eax)
        {
            if (!filter) return;

            filter.decayTime = Clamp(eax.DecayTime, 0.1f, 20f, 1f);
            filter.decayHFRatio = Clamp(eax.DecayHFRatio, 0.1f, 2f, 0.5f);
            filter.hfReference = Clamp(eax.HFReference, 1000f, 20000f, 5000f);
            filter.lfReference = Clamp(eax.LFReference, 20f, 1000f, 250f);
            filter.reflectionsDelay = Clamp(eax.ReflectionsDelay, 0f, 0.3f);
            filter.reverbDelay = Clamp(eax.LateReverbDelay, 0f, 0.1f);

            filter.density = Clamp(eax.Density * 100f, 0f, 100f);
            filter.diffusion = Clamp(eax.Diffusion * 100f, 0f, 100f);

            filter.room = GainToMillibels(eax.Gain, -10000f, 0f);
            filter.roomHF = GainToMillibels(eax.GainHF, -10000f, 0f);
            filter.roomLF = GainToMillibels(eax.GainLF, -10000f, 0f);
            filter.reflectionsLevel = GainToMillibels(eax.ReflectionsGain, -10000f, 1000f);
            filter.reverbLevel = GainToMillibels(eax.LateReverbGain, -10000f, 2000f);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float GainToMillibels(float linearGain, float minMb, float maxMb)
        {
            var safeGain = Clamp(linearGain, 1e-5f, 1f, 1e-5f);
            var mB = 2000f * Mathf.Log10(safeGain);
            return Mathf.Clamp(mB, minMb, maxMb);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryGetAt<T>(this List<T> list, int index, out T value)
        {
            if ((uint)index < (uint)list.Count)
            {
                value = list[index];
                return true;
            }

            value = default;
            return false;
        }
    }
}