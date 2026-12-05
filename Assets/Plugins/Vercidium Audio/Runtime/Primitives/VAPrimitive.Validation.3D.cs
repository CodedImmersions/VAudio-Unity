#if UNITY_EDITOR && !VAUDIO_2D_IMPORTED
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VAudioUnity
{
    public partial class VAPrimitive
    {
        private static Mesh _cubeMesh, _sphereMesh, _cylinderMesh, _capsuleMesh, _quadMesh, _planeMesh;

        private static bool _meshCacheBuilt;
        private static bool _meshCachePending;

        private static partial bool EnsureDetectionReady()
        {
            if (_meshCacheBuilt) return true;
            if (_meshCachePending) return false;

            _meshCachePending = true;
            EditorApplication.delayCall += BuildMeshCache;
            return false;
        }

        private partial bool TryDetectShape(out PrimitiveType detected, bool logErrors)
        {
            //first try detecting by mesh filter
            var meshFilter = GetSourceMeshFilter();
            if (meshFilter)
            {
                var sharedMesh = meshFilter.sharedMesh;

                if (!sharedMesh)
                {
                    if (logErrors)
                        Debug.LogWarning(
                            $"{nameof(VAPrimitive)} on GameObject '{name}' in scene '{gameObject.scene.name}' has Primitive Type set to Mesh, but its MeshFilter has no mesh assigned.",
                            this);
                }
                else if (!sharedMesh.isReadable && logErrors)
                {
                    Debug.LogError(
                        $"{nameof(VAPrimitive)} on GameObject '{name}' in scene '{gameObject.scene.name}' has the Primitive Type set to Mesh, but the mesh does not have Read/Write enabled. " +
                        $"Please find Mesh '{sharedMesh.name}' and enable Read/Write.", this);
                }

                detected = sharedMesh switch
                {
                    _ when sharedMesh == _cubeMesh => PrimitiveType.Prism,
                    _ when sharedMesh == _sphereMesh => PrimitiveType.Sphere,
                    _ when sharedMesh == _cylinderMesh => PrimitiveType.Cylinder,
                    _ when sharedMesh == _capsuleMesh => PrimitiveType.Capsule,
                    _ when sharedMesh == _quadMesh => PrimitiveType.Plane,
                    _ when sharedMesh == _planeMesh => PrimitiveType.Plane,
                    _ => PrimitiveType.Mesh
                };
                return true;
            }

            //then we try collider-based matching if there's no mesh filter
            if (TryGetComponent(out Collider coll))
            {
                detected = coll switch
                {
                    BoxCollider => PrimitiveType.Prism,
                    SphereCollider => PrimitiveType.Sphere,
                    CapsuleCollider => PrimitiveType.Capsule,
                    _ => PrimitiveType.Mesh
                };
                return true;
            }

            //if neither exist, we fall back to an error instead
            if (logErrors) Debug.LogError($"Unable to detect the shape of '{name}'!", this);
            detected = type;
            return false;
        }

        private partial bool TryGetSourceSize(out Vector3 size, bool logErrors)
        {
            if (GetSourceMeshFilter() is { sharedMesh: not null } mf)
            {
                var sourceTransform = _meshSourceTransform ? _meshSourceTransform : transform;
                var scale = sourceTransform.lossyScale;
                size = Vector3.Scale(mf.sharedMesh.bounds.size,
                    new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                return true;
            }

            var absScale = transform.lossyScale;
            absScale = new Vector3(Mathf.Abs(absScale.x), Mathf.Abs(absScale.y), Mathf.Abs(absScale.z));
            if (TryGetComponent(out BoxCollider box))
            {
                size = Vector3.Scale(box.size, absScale);
                return true;
            }

            if (TryGetComponent(out SphereCollider sphere))
            {
                var diameter = sphere.radius * 2f;
                size = new Vector3(diameter * absScale.x, diameter * absScale.y, diameter * absScale.z);
                return true;
            }

            if (TryGetComponent(out CapsuleCollider capsule))
            {
                var diameter = capsule.radius * 2f;
                var localSize = capsule.direction switch
                {
                    0 => new Vector3(Mathf.Max(diameter, capsule.height), diameter, diameter),
                    2 => new Vector3(diameter, diameter, Mathf.Max(diameter, capsule.height)),
                    _ => new Vector3(diameter, Mathf.Max(diameter, capsule.height), diameter)
                };
                size = Vector3.Scale(localSize, absScale);
                return true;
            }

            if (logErrors) Debug.LogError($"Unable to auto-detect size for '{name}'!", this);
            size = Vector3.zero;
            return false;
        }

        private static void BuildMeshCache()
        {
            EditorApplication.delayCall -= BuildMeshCache;

            var previewScene = EditorSceneManager.NewPreviewScene();

            _cubeMesh = GetPrimitiveMesh(UnityEngine.PrimitiveType.Cube, previewScene);
            _sphereMesh = GetPrimitiveMesh(UnityEngine.PrimitiveType.Sphere, previewScene);
            _cylinderMesh = GetPrimitiveMesh(UnityEngine.PrimitiveType.Cylinder, previewScene);
            _capsuleMesh = GetPrimitiveMesh(UnityEngine.PrimitiveType.Capsule, previewScene);
            _quadMesh = GetPrimitiveMesh(UnityEngine.PrimitiveType.Quad, previewScene);
            _planeMesh = GetPrimitiveMesh(UnityEngine.PrimitiveType.Plane, previewScene);

            EditorSceneManager.ClosePreviewScene(previewScene);

            _meshCacheBuilt = true;
            _meshCachePending = false;

#if UNITY_6000_4_OR_NEWER
            foreach (var script in FindObjectsByType<VAPrimitive>())
#else
            foreach (var script in FindObjectsByType<VAPrimitive>(FindObjectsSortMode.None))
#endif
            {
                if (script.shapeDetection != PrimitiveDetection.Auto &&
                    script.sizeDetection != PrimitiveDetection.Auto) continue;

                var typeBefore = script.type;
                var dataBefore = script.primitiveData != null ? new List<float>(script.primitiveData) : null;

                script.ValidatePrimitive(false);

                var changed = script.type != typeBefore || !ListsEqual(script.primitiveData, dataBefore);
                if (changed) EditorUtility.SetDirty(script);
            }
        }

        private static bool ListsEqual(List<float> a, List<float> b)
        {
            if (a == null || b == null) return a == b;
            if (a.Count != b.Count) return false;
            for (var i = 0; i < a.Count; i++)
                if (!Mathf.Approximately(a[i], b[i]))
                    return false;
            return true;
        }

        private static Mesh GetPrimitiveMesh(UnityEngine.PrimitiveType primitiveType, Scene scene)
        {
            var temp = GameObject.CreatePrimitive(primitiveType);
            SceneManager.MoveGameObjectToScene(temp, scene);
            temp.hideFlags = HideFlags.HideAndDontSave;
            var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(temp);
            return mesh;
        }
    }
}
#endif