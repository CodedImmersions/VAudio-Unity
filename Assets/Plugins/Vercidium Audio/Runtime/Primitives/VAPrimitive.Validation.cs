#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace VAudioUnity
{
    public partial class VAPrimitive
    {
        public static IEnumerable<PrimitiveType> AvailableTypes => Specs.Keys;

        private void OnValidate()
        {
            if (Application.isPlaying && _primitive != null) UpdateMaterial();

            if (!EnsureDetectionReady()) return;
            ValidatePrimitive();
        }

        public static SizeField[] GetSizeFields(PrimitiveType primitiveType)
        {
            return Specs.TryGetValue(primitiveType, out var spec) ? spec.Fields : Array.Empty<SizeField>();
        }

        private static partial bool EnsureDetectionReady();
        private partial bool TryDetectShape(out PrimitiveType detected, bool logErrors);
        private partial bool TryGetSourceSize(out Vector3 size, bool logErrors);


        internal void ValidatePrimitive(bool logErrors = true)
        {
            if (shapeDetection == PrimitiveDetection.Auto)
            {
                if (!TryDetectShape(out var detected, logErrors)) return;
                type = detected;
            }

            if (!Specs.TryGetValue(type, out var spec))
            {
                if (logErrors)
                    Debug.LogError($"Primitive type '{type}' on '{name}' is not available in {DimensionName} mode.",
                        this);
                return;
            }


            if (spec.AutoSize == null) sizeDetection = PrimitiveDetection.Auto;

            if (sizeDetection == PrimitiveDetection.Auto)
            {
                if (spec.AutoSize == null)
                {
                    primitiveData = new List<float>(0);
                }
                else
                {
                    if (!TryGetSourceSize(out var size, logErrors)) return;
                    primitiveData = new List<float>(spec.AutoSize(size));
                }
            }
            else if (primitiveData == null || primitiveData.Count < GetMinFloatCount(type, primitiveData))
            {
                primitiveData = GetDefaultData(type);
            }
        }

        private static int GetMinFloatCount(PrimitiveType primitiveType, List<float> existingData = null)
        {
            var count = 0;
            foreach (var field in GetSizeFields(primitiveType))
                switch (field.Kind)
                {
                    case SizeFieldKind.Float:
                        count += 1;
                        break;
                    case SizeFieldKind.Vector2:
                        count += 2;
                        break;
                    case SizeFieldKind.Voxel:
                        int w = 1, h = 1, d = 1;
                        if (existingData != null && existingData.Count >= count + 3)
                        {
                            w = Mathf.Max(1, Mathf.RoundToInt(existingData[count]));
                            h = Mathf.Max(1, Mathf.RoundToInt(existingData[count + 1]));
                            d = Mathf.Max(1, Mathf.RoundToInt(existingData[count + 2]));
                        }

                        count += 3 + w * h * d;
                        break;
                    default:
                        throw new InvalidOperationException();
                }

            return count;
        }

        private static List<float> GetDefaultData(PrimitiveType primitiveType)
        {
            var data = new List<float>();
            foreach (var field in GetSizeFields(primitiveType))
                data.AddRange(field.Kind switch
                {
                    SizeFieldKind.Float => new[] { 1f },
                    SizeFieldKind.Vector2 => new[] { 0f, 0f },
                    SizeFieldKind.Voxel => new[] { 1f, 1f, 1f, 0f },
                    _ => Array.Empty<float>()
                });

            return data;
        }
    }
}
#endif