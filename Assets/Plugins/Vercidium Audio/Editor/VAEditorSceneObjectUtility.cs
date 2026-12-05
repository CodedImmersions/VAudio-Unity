using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VAudioUnity.Editor
{
    public static class VAEditorSceneObjectUtility
    {
        #region Source Conversion

        [MenuItem("GameObject/Vercidium Audio/Convert to VA Raytraced Source", false, 301)]
        private static void ConvertToRaytracedSource()
        {
            foreach (var obj in Selection.gameObjects)
            {
                var source = EnsureAudioSource(obj);
                ConfigureRaytracedAudioSource(source);
                RemoveOtherSourceTypes<VARaytracedSource>(obj);
                if (!obj.TryGetComponent(out VARaytracedSource _)) obj.AddComponent<VARaytracedSource>();
            }
        }

        [MenuItem("GameObject/Vercidium Audio/Convert to VA Relative Source", false, 302)]
        private static void ConvertToRelativeSource()
        {
            foreach (var obj in Selection.gameObjects)
            {
                EnsureAudioSource(obj);
                RemoveOtherSourceTypes<VARelativeSource>(obj);
                if (!obj.TryGetComponent(out VARelativeSource _)) obj.AddComponent<VARelativeSource>();
            }
        }

        [MenuItem("GameObject/Vercidium Audio/Convert to VA Ambient Source", false, 303)]
        private static void ConvertToAmbientSource()
        {
            foreach (var obj in Selection.gameObjects)
            {
                var source = EnsureAudioSource(obj);
                source.spatialBlend = 0f;
                RemoveOtherSourceTypes<VAAmbientSource>(obj);
                if (!obj.TryGetComponent(out VAAmbientSource _)) obj.AddComponent<VAAmbientSource>();
            }
        }

        [MenuItem("GameObject/Vercidium Audio/Convert to VA Continuous Source", false, 304)]
        private static void ConvertToContinuousSource()
        {
            foreach (var obj in Selection.gameObjects)
            {
                var source = EnsureAudioSource(obj);
                ConfigureRaytracedAudioSource(source);
                RemoveOtherSourceTypes<VAContinuousSource>(obj);
                if (!obj.TryGetComponent(out VAContinuousSource _)) obj.AddComponent<VAContinuousSource>();
            }
        }

        private static AudioSource EnsureAudioSource(GameObject obj)
        {
            if (!obj.TryGetComponent(out AudioSource source)) source = obj.AddComponent<AudioSource>();
            return source;
        }

        private static void ConfigureRaytracedAudioSource(AudioSource source)
        {
            source.spatialBlend = 1f;
            source.maxDistance = 20f;
            source.rolloffMode = AudioRolloffMode.Linear;
        }

        private static void RemoveOtherSourceTypes<TSource>(GameObject obj) where TSource : Component
        {
            RemoveIfDifferentType<VARaytracedSource, TSource>(obj);
            RemoveIfDifferentType<VARelativeSource, TSource>(obj);
            RemoveIfDifferentType<VAAmbientSource, TSource>(obj);
            RemoveIfDifferentType<VAContinuousSource, TSource>(obj);
        }

        private static void RemoveIfDifferentType<TExisting, TSource>(GameObject obj)
            where TExisting : Component
            where TSource : Component
        {
            if (typeof(TExisting) == typeof(TSource)) return;
            if (obj.TryGetComponent<TExisting>(out var existing)) Object.DestroyImmediate(existing);
        }


        [MenuItem("GameObject/Vercidium Audio/Convert to VA Raytraced Source", true)]
        private static bool CanConvertToRaytracedSource()
        {
            return CanConvertTo<VARaytracedSource>();
        }

        [MenuItem("GameObject/Vercidium Audio/Convert to VA Relative Source", true)]
        private static bool CanConvertToRelativeSource()
        {
            return CanConvertTo<VARelativeSource>();
        }

        [MenuItem("GameObject/Vercidium Audio/Convert to VA Ambient Source", true)]
        private static bool CanConvertToAmbientSource()
        {
            return CanConvertTo<VAAmbientSource>();
        }

        [MenuItem("GameObject/Vercidium Audio/Convert to VA Continuous Source", true)]
        private static bool CanConvertToContinuousSource()
        {
            return CanConvertTo<VAContinuousSource>();
        }


        private static bool CanConvertTo<TSource>() where TSource : Component
        {
            var selectedObjects = Selection.gameObjects;
            if (selectedObjects == null || selectedObjects.Length == 0) return false;

            return selectedObjects.All(selectedObject =>
                selectedObject != null && selectedObject.GetComponent<TSource>() == null);
        }

        #endregion


        #region Primitives

        [MenuItem("GameObject/Vercidium Audio/Prism Primitive", false, 320)]
        public static void CreatePrism()
        {
            CreatePrimitiveBase("Prism Primitive", PrimitiveType.Prism);
        }

        [MenuItem("GameObject/Vercidium Audio/Sphere Primitive", false, 321)]
        public static void CreateSphere()
        {
            CreatePrimitiveBase("Sphere Primitive", PrimitiveType.Sphere);
        }

        [MenuItem("GameObject/Vercidium Audio/Capsule Primitive", false, 322)]
        public static void CreateCapsule()
        {
            CreatePrimitiveBase("Capsule Primitive", PrimitiveType.Capsule);
        }

        [MenuItem("GameObject/Vercidium Audio/Cylinder Primitive", false, 323)]
        public static void CreateCylinder()
        {
            CreatePrimitiveBase("Cylinder Primitive", PrimitiveType.Cylinder);
        }

        [MenuItem("GameObject/Vercidium Audio/Plane Primitive", false, 324)]
        public static void CreatePlane()
        {
            CreatePrimitiveBase("Plane Primitive", PrimitiveType.Plane);
        }

        private static void CreatePrimitiveBase(string name, PrimitiveType type)
        {
            var obj = GameObject.CreatePrimitive(VaPrimitiveToUnityPrimitive(type));
            obj.name = name;
            if (Selection.activeGameObject != null) obj.transform.SetParent(Selection.activeGameObject.transform);

            obj.AddComponent<VAPrimitive>();

            var c = SceneView.lastActiveSceneView.camera;
            obj.transform.position = c.transform.position + c.transform.forward * 5;

            Selection.activeGameObject = obj;
        }

        private static UnityEngine.PrimitiveType VaPrimitiveToUnityPrimitive(PrimitiveType primitive)
        {
            return primitive switch
            {
                PrimitiveType.Prism => UnityEngine.PrimitiveType.Cube,
                PrimitiveType.Sphere => UnityEngine.PrimitiveType.Sphere,
                PrimitiveType.Capsule => UnityEngine.PrimitiveType.Capsule,
                PrimitiveType.Cylinder => UnityEngine.PrimitiveType.Cylinder,
                PrimitiveType.Plane => UnityEngine.PrimitiveType.Plane,
                _ => UnityEngine.PrimitiveType.Cube
            };
        }

        #endregion
    }
}