#if !VAUDIO_2D_IMPORTED
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using static VAudioUnity.Helpers;

#if VAUDIO_C_SDK_IMPORTED
using vaudionativewrapper;
using vaudionativewrapper.managed;
using VAudioMesh = vaudionativewrapper.managed.Mesh;

#else
using VAudioMesh = vaudio.Mesh;
#endif

namespace VAudioUnity
{
    public partial class VAPrimitive
    {
        private const string DimensionName = "3D";
        private const PrimitiveType DefaultType = PrimitiveType.Prism;
        private const PrimitiveDetection DefaultDetection = PrimitiveDetection.Auto;


        private Matrix4x4 _matrix;
        private Vector3 _matrixPos;
        private Quaternion _matrixRot;

        private Transform _meshSourceTransform;

        private Matrix4x4 _scaledMatrix;

        private Matrix4x4 Matrix
        {
            get
            {
                if (_matrixPos == transform.position && _matrixRot == transform.rotation) return _matrix;

                _matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
                _matrixPos = transform.position;
                _matrixRot = transform.rotation;
                return _matrix;
            }
        }

        private Matrix4x4 ScaledMatrix
        {
            get
            {
                var sourceTransform = _meshSourceTransform ? _meshSourceTransform : transform;
                var sourceMatrix = sourceTransform.localToWorldMatrix;
                if (_scaledMatrix.Equals(sourceMatrix)) return _scaledMatrix;

                _scaledMatrix = sourceMatrix;
                return _scaledMatrix;
            }
        }

        private static float RadialSize(Vector3 s)
        {
            return Mathf.Max(s.x, s.z) * 0.5f;
        }

        private static partial Dictionary<PrimitiveType, PrimitiveSpec> BuildSpecs()
        {
            return new Dictionary<PrimitiveType, PrimitiveSpec>
            {
                [PrimitiveType.Mesh] = new(Array.Empty<SizeField>(), p => p.CreateMeshPrimitive()),
                [PrimitiveType.Voxel] = new(new[] { new SizeField("Voxels", SizeFieldKind.Voxel) },
                    p => p.CreateVoxelPrimitive()),

                [PrimitiveType.Triangle] = new(
                    new[]
                    {
                        new SizeField("A", SizeFieldKind.Vector2), new SizeField("B", SizeFieldKind.Vector2),
                        new SizeField("C", SizeFieldKind.Vector2)
                    }, p => new TrianglePrimitive { material = (MaterialType)p.material },
                    s => new[] { -s.x / 2, 0f, s.x / 2, 0f, 0f, s.z }),

                [PrimitiveType.Plane] = new(new[] { new SizeField("Width"), new SizeField("Length") },
                    p => new PlanePrimitive
                    {
                        material = (MaterialType)p.material, width = p.primitiveData[0], height = p.primitiveData[1]
                    },
                    s => new[] { s.x, s.z }),

                [PrimitiveType.Disk] = new(new[] { new SizeField("Radius") },
                    p => new DiskPrimitive { material = (MaterialType)p.material, radius = p.primitiveData[0] },
                    s => new[] { RadialSize(s) }),

                [PrimitiveType.Prism] = new(
                    new[] { new SizeField("Width"), new SizeField("Height"), new SizeField("Depth") },
                    p => new PrismPrimitive
                    {
                        material = (MaterialType)p.material,
                        size = ToNative(new Vector3(p.primitiveData[0], p.primitiveData[1], p.primitiveData[2]))
                    }, s => new[] { s.x, s.y, s.z }),

                [PrimitiveType.TriangularPrism] = new(new[] { new SizeField("Circumradius"), new SizeField("Length") },
                    p => new TriangularPrismPrimitive
                    {
                        material = (MaterialType)p.material, radius = p.primitiveData[0], length = p.primitiveData[1]
                    },
                    s => new[] { RadialSize(s), s.y }),

                [PrimitiveType.Sphere] = new(new[] { new SizeField("Radius") },
                    p => new SpherePrimitive { material = (MaterialType)p.material, radius = p.primitiveData[0] },
                    s => new[] { RadialSize(s) }),

                [PrimitiveType.Hemisphere] = new(new[] { new SizeField("Radius") },
                    p => new HemispherePrimitive { material = (MaterialType)p.material, radius = p.primitiveData[0] },
                    s => new[] { RadialSize(s) }),

                [PrimitiveType.Cylinder] = new(new[] { new SizeField("Radius"), new SizeField("Length") },
                    p => new CylinderPrimitive
                    {
                        material = (MaterialType)p.material, radius = p.primitiveData[0], length = p.primitiveData[1]
                    },
                    s => new[] { RadialSize(s), s.y }),

                [PrimitiveType.Capsule] = new(new[] { new SizeField("Radius"), new SizeField("Length") },
                    p => new CapsulePrimitive
                    {
                        material = (MaterialType)p.material, radius = p.primitiveData[0],
                        length = Mathf.Max(0f, p.primitiveData[1] - p.primitiveData[0] * 2f)
                    }, s => new[] { RadialSize(s), s.y }),

                [PrimitiveType.Cone] = new(new[] { new SizeField("Radius"), new SizeField("Height") },
                    p => new ConePrimitive
                    {
                        material = (MaterialType)p.material, radius = p.primitiveData[0], height = p.primitiveData[1]
                    },
                    s => new[] { RadialSize(s), s.y }),

                [PrimitiveType.TriangularCone] = new(new[] { new SizeField("Circumradius"), new SizeField("Height") },
                    p => new TriangularConePrimitive
                    {
                        material = (MaterialType)p.material, radius = p.primitiveData[0], height = p.primitiveData[1]
                    },
                    s => new[] { RadialSize(s), s.y }),

                [PrimitiveType.RectangularCone] = new(
                    new[] { new SizeField("Radius"), new SizeField("Length"), new SizeField("Height") },
                    p => new RectangularConePrimitive
                    {
                        material = (MaterialType)p.material, width = p.primitiveData[0] * 2,
                        length = p.primitiveData[1],
                        height = p.primitiveData[2]
                    }, s => new[] { s.x * 0.5f, s.z, s.y })
            };
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private Vector3 World(Vector3 local)
        {
            return Matrix.MultiplyPoint3x4(local);
        }

        private partial void SyncNative()
        {
            switch (_primitive)
            {
                case TrianglePrimitive p:
                    p.position0 = ToNative(World(new Vector3(primitiveData[0], 0f, primitiveData[1])));
                    p.position1 = ToNative(World(new Vector3(primitiveData[2], 0f, primitiveData[3])));
                    p.position2 = ToNative(World(new Vector3(primitiveData[4], 0f, primitiveData[5])));
                    break;
                case MeshPrimitive p: p.transform = ToNative(ScaledMatrix); break;
                case SpherePrimitive p: p.center = ToNative(transform.position); break;
                case PlanePrimitive p: p.transform = ToNative(Matrix); break;
                case DiskPrimitive p: p.transform = ToNative(Matrix); break;
                case PrismPrimitive p: p.transform = ToNative(Matrix); break;
                case TriangularPrismPrimitive p: p.transform = ToNative(Matrix); break;
                case VoxelPrimitive p: p.transform = ToNative(Matrix); break;
                case HemispherePrimitive p: p.transform = ToNative(Matrix); break;
                case CylinderPrimitive p: p.transform = ToNative(Matrix); break;
                case CapsulePrimitive p: p.transform = ToNative(Matrix); break;
                case ConePrimitive p: p.transform = ToNative(Matrix); break;
                case TriangularConePrimitive p: p.transform = ToNative(Matrix); break;
                case RectangularConePrimitive p: p.transform = ToNative(Matrix); break;
            }
        }

        private MeshFilter GetSourceMeshFilter()
        {
            if ((TryGetComponent(out MeshFilter mf) && mf.sharedMesh) || !TryGetComponent(out LODGroup lodGroup))
            {
                _meshSourceTransform = transform;
                return mf;
            }

            var lods = lodGroup.GetLODs();
            if (lods.Length == 0) return null;

            foreach (var renderer1 in lods[0].renderers)
            {
                if (!renderer1 || !renderer1.TryGetComponent(out MeshFilter lodMf) || !lodMf.sharedMesh) continue;

                _meshSourceTransform = renderer1.transform;
                return lodMf;
            }

            return null;
        }

        private MeshPrimitive CreateMeshPrimitive()
        {
            var meshFilter = GetSourceMeshFilter();
            var sharedMesh = meshFilter ? meshFilter.sharedMesh : null;
            if (!sharedMesh)
            {
                Debug.LogWarning(
                    "Unable to create mesh primitive: no MeshFilter with a mesh was found on this object or its LODGroup's LOD0 renderers.",
                    gameObject);
                return null;
            }

            try
            {
                //this is only here to push the function to the catch state, so I don't have to duplicate code.
                if (!sharedMesh.isReadable) throw new InvalidOperationException();

#if UNITY_6000_4_OR_NEWER
                var meshId = sharedMesh.GetEntityId();
#else
                var meshId = sharedMesh.GetInstanceID();
#endif
                if (_world.Meshes.TryGetValue(meshId, out var cachedMesh))
                    return new MeshPrimitive((MaterialType)material, cachedMesh, ToNative(ScaledMatrix));

                var sourceVertices = new List<Vector3>(sharedMesh.vertexCount);
                sharedMesh.GetVertices(sourceVertices);
                var sourceNormals = new List<Vector3>(sharedMesh.vertexCount);
                sharedMesh.GetNormals(sourceNormals);

                var totalIndices = 0;
                for (var submesh = 0; submesh < sharedMesh.subMeshCount; submesh++)
                    totalIndices = checked(totalIndices + (int)sharedMesh.GetIndexCount(submesh));

                var triangles = new List<int>(totalIndices);
                var submeshTriangles = new List<int>();
                for (var submesh = 0; submesh < sharedMesh.subMeshCount; submesh++)
                {
                    submeshTriangles.Clear();
                    sharedMesh.GetTriangles(submeshTriangles, submesh);

                    if (sourceNormals.Count == sourceVertices.Count)
                        for (var i = 0; i + 2 < submeshTriangles.Count; i += 3)
                        {
                            var i0 = submeshTriangles[i];
                            var i1 = submeshTriangles[i + 1];
                            var i2 = submeshTriangles[i + 2];
                            var faceNormal = Vector3.Cross(sourceVertices[i2] - sourceVertices[i0],
                                sourceVertices[i1] - sourceVertices[i0]);

                            if (faceNormal.sqrMagnitude > 0f && sourceNormals[i0].sqrMagnitude > 0f &&
                                Vector3.Dot(faceNormal, sourceNormals[i0]) < 0f)
                            {
                                submeshTriangles[i + 1] = i2;
                                submeshTriangles[i + 2] = i1;
                            }
                        }

                    triangles.AddRange(submeshTriangles);
                }

                if (triangles.Count == 0)
                {
                    VALogger.LogError(
                        $"Unable to create mesh primitive: mesh '{sharedMesh.name}' on GameObject '{gameObject.name}' has no triangles.",
                        gameObject);
                    return null;
                }

                var flatVertices = new Vector[triangles.Count];
                for (var i = 0; i < triangles.Count; i++) flatVertices[i] = ToNative(sourceVertices[triangles[i]]);

                var bounds = sharedMesh.bounds;
                var mesh = new VAudioMesh(flatVertices, ToNative(bounds.min), ToNative(bounds.max));
                _world.Meshes.Add(meshId, mesh);

                return new MeshPrimitive((MaterialType)material, mesh, ToNative(ScaledMatrix));
            }
            catch (Exception)
            {
                VALogger.LogError(
                    $"Unable to get vertices and triangles of mesh '{sharedMesh.name}' on GameObject " +
                    $"'{gameObject.name}'. This is most likely do to Read/Write not being enabled on the mesh.",
                    gameObject);
                return null;
            }
        }

        private VoxelPrimitive CreateVoxelPrimitive()
        {
            var vd = voxelData;
            var primitive = new VoxelPrimitive(vd.width, vd.height, vd.depth) { scale = vd.voxelScale };

            for (var z = 0; z < vd.depth; z++)
            for (var y = 0; y < vd.height; y++)
            for (var x = 0; x < vd.width; x++)
                primitive[x, y, z] = vd.voxels[z * vd.height * vd.width + y * vd.width + x].material;

            primitive.SetDataDirty();
            return primitive;
        }
    }
}
#endif