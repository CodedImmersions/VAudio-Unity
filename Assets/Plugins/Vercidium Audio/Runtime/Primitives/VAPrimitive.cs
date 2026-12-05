using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
#if VAUDIO_C_SDK_IMPORTED
using vaudionativewrapper;
using vaudionativewrapper.managed;
#endif

namespace VAudioUnity
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(VAWorld.PrimitiveExecutionOrder)]
    [AddComponentMenu("Vercidium Audio/VA Primitive")]

#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
#endif
    public partial class VAPrimitive : MonoBehaviour
    {
        public int Material
        {
            get => material;
            set
            {
                material = value;
                UpdateMaterial();
            }
        }

        [SerializeField] internal int material = (int)MaterialType.Concrete;

        public PrimitiveDetection shapeDetection = DefaultDetection;

        [ReadOnlyIf("shapeDetection", PrimitiveDetection.Auto)]
        public PrimitiveType type = DefaultType;

        [Space] public PrimitiveDetection sizeDetection = DefaultDetection;

        public List<float> primitiveData = new();
        public VoxelGridData voxelData = new();

        private Primitive _primitive;
        private VAWorld _world;
        private Coroutine _initRoutine;

        private partial void SyncNative();
        private static partial Dictionary<PrimitiveType, PrimitiveSpec> BuildSpecs();
        private static Dictionary<PrimitiveType, PrimitiveSpec> Specs => _specs ??= BuildSpecs();
        private static Dictionary<PrimitiveType, PrimitiveSpec> _specs;


        private void OnEnable()
        {
            if (VAWorld.Initialized) Initialize();
            else _initRoutine = StartCoroutine(WaitForWorldInit());
        }

        private void OnDisable()
        {
            if (_initRoutine != null)
            {
                StopCoroutine(_initRoutine);
                _initRoutine = null;
            }

            VAWorld.OnUpdate -= OnUpdate;

            if (_world == null || _primitive == null) return;
            _world.DeregisterPrimitive(ref _primitive);
            _primitive = null;
        }

        private IEnumerator WaitForWorldInit()
        {
            yield return new WaitUntil(() => VAWorld.Initialized);
            _initRoutine = null;
            if (!isActiveAndEnabled) yield break;
            Initialize();
        }

        private void Initialize()
        {
            if (!isActiveAndEnabled || _primitive != null) return;
            VALogger.Log("Initializing primitive", gameObject);

            _world = VAWorld.Instance;
            _primitive = CreateNativePrimitive();

            if (_primitive == null) return;

            SyncTransform(true);
            _world.RegisterPrimitive(_primitive);

            VAWorld.OnUpdate += OnUpdate;
        }

        private Primitive CreateNativePrimitive()
        {
            if (Specs.TryGetValue(type, out var spec)) return spec.Create(this);
            VALogger.LogError(
                $"Primitive type '{type}' on '{gameObject.name}' is not available in {DimensionName} mode.",
                gameObject);
            return null;
        }

        private void OnUpdate()
        {
            if (_primitive == null) return;
            SyncTransform();
        }

        private void SyncTransform(bool forceSync = false)
        {
            if (_primitive == null) return;
            if (!transform.hasChanged && !forceSync) return;

            SyncNative();

            if (transform.hasChanged) transform.hasChanged = false;
        }

        private void UpdateMaterial()
        {
            if (_primitive == null) return;
            _primitive.material = (MaterialType)material;
        }

        //3D types, matrices, mesh/voxel creation: VAPrimitive.3D.cs
        //2D types: VAPrimitive.2D.cs
        //Validation/Editor methods: VAPrimitive.Validation.cs (.3D/.2D)
        //Custom Inspector in Editor/VAudioPrimitiveEditor.cs
    }


    public enum PrimitiveType
    {
        // 3D (0-99 reserved)
        Mesh = 0,
        Voxel = 1,

        //Flat
        Triangle = 10,
        Plane = 11,
        Disk = 12,

        //Prism
        Prism = 13,
        TriangularPrism = 14,

        //Circular
        Sphere = 20,
        Hemisphere = 21,
        Cylinder = 22,
        Capsule = 23,

        //Cone
        Cone = 30,
        TriangularCone = 31,
        RectangularCone = 32,


        // 2D (100-199 reserved)
        Box = 100,
        Circle = 101,
        Oval = 102,
        Line = 103,
        Polygon = 104,
        Path = 105,
        Grid = 106
    }

    public enum PrimitiveDetection
    {
        Auto = 0,
        Manual = 1
    }

    internal readonly struct PrimitiveSpec
    {
        public readonly SizeField[] Fields;
        public readonly Func<VAPrimitive, Primitive> Create;
        public readonly Func<Vector3, float[]> AutoSize;

        public PrimitiveSpec(SizeField[] fields, Func<VAPrimitive, Primitive> create,
            Func<Vector3, float[]> autoSize = null)
        {
            Fields = fields;
            Create = create;
            AutoSize = autoSize;
        }
    }

    public readonly struct SizeField
    {
        public readonly string Label;
        public readonly SizeFieldKind Kind;

        public SizeField(string label, SizeFieldKind kind = SizeFieldKind.Float)
        {
            Label = label;
            Kind = kind;
        }
    }

    public enum SizeFieldKind
    {
        Float = 0,
        Vector2 = 1,
        Voxel = 2
    }

    [Serializable]
    public struct Voxel
    {
        public MaterialType material;
    }

    [Serializable]
    public class VoxelGridData
    {
        public float voxelScale = 1f;
        public int width = 1, height = 1, depth = 1;
        public List<Voxel> voxels = new() { new Voxel() };

        public void Resize(int newW, int newH, int newD)
        {
            newW = Mathf.Max(1, newW);
            newH = Mathf.Max(1, newH);
            newD = Mathf.Max(1, newD);
            var resized = new List<Voxel>(newW * newH * newD);

            for (var z = 0; z < newD; z++)
            for (var y = 0; y < newH; y++)
            for (var x = 0; x < newW; x++)
                resized.Add(x < width && y < height && z < depth
                    ? voxels[z * height * width + y * width + x]
                    : new Voxel());

            voxels = resized;
            width = newW;
            height = newH;
            depth = newD;
        }
    }
}