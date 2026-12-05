using System;
using System.Collections.Generic;
using UnityEngine;
using Color = UnityEngine.Color;
using static VAudioUnity.Helpers;

#if VAUDIO_C_SDK_IMPORTED
using System.Runtime.CompilerServices;
using vaudionativewrapper;
using vaudionativewrapper.managed;
using Mesh = vaudionativewrapper.managed.Mesh;

#else
using Mesh = vaudio.Mesh;
#endif

// ReSharper disable MemberCanBePrivate.Global

namespace VAudioUnity
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(WorldExecutionOrder)]
    [AddComponentMenu("Vercidium Audio/VA World")]

#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class VAWorld : MonoBehaviour
#else
    public class VAWorld : MonoBehaviour
#endif
    {
        public static VAWorld Instance { get; private set; }

        //inspector variables
        public bool initializeOnStart = true;
        public bool dontDestroyOnLoad = true;

        [Header("VAudio Settings")]
        [Tooltip(
            "Whether Emitters outside the world have zero occlusion/permeation energy (true) or maximum energy (false).")]
        public bool emittersOutsideTheWorldAreMuffled;

        [Tooltip("Whether occlusion rays should be affected by the world bounds material.")]
        public bool occlusionRaysLoseEnergyFromBounds;

        [Space]
        [Min(1)]
        [Tooltip(
            "The maximum number of grouped EAX reverb properties shared across all emitters that affect grouped EAX." +
            " Higher values increase accuracy but are more expensive to run.")]
        public int maxGroupedEaxCount = 5;

        [Min(1)]
        [Tooltip(
            "The number of work items to split trails across for load balancing. A higher value helps evenly distribute work across all threads.")]
        public int workItemCount = 128;

        [Min(float.Epsilon)]
        [Tooltip("Inverse speed of sound in seconds per meter. Defaults to 1/343. Affects reverb calculation.")]
        public float inverseSpeedOfSound = 1f / 343f;

        [Min(float.Epsilon)]
        [Tooltip("The epsilon value used for raytracing and primitive intersections. Defaults to 0.01.")]
        public float epsilon = 0.01f;

        [Min(float.Epsilon)]
        [Tooltip("Low-frequency reference (Hz) for air absorption, reverb, and material scattering.")]
        public float referenceFrequencyLF = 300f;

        [Min(float.Epsilon)]
        [Tooltip("High-frequency reference (Hz) for air absorption, reverb, and material scattering.")]
        public float referenceFrequencyHF = 4000f;

        [Space(10)] [Tooltip("The (world space) center of the current world.")]
        public Vector3 worldCenter = Vector3.zero;

        [Tooltip("The (world space) size of the current world.")]
        public Vector3 worldSize = new(100f, 50f, 100f);

        [Header("Debug")] public LogLevel logLevel = LogLevel.Info;
        public bool logMemoryAllocations;

        //privates
        private bool _paused;
#if VAUDIO_C_SDK_IMPORTED
        private int _emitterRemovalsInFlight;
#endif
        private static bool HasActiveListener => VAListener.Instance != null && VAListener.Instance.HasEmitter;

        private readonly List<Emitter> _emitters = new();
        private readonly List<Primitive> _primitives = new();
        private readonly HashSet<int> _registeredMaterialIds = new();

#if UNITY_6000_4_OR_NEWER
        internal readonly Dictionary<EntityId, Mesh> Meshes = new();
#else
        internal readonly Dictionary<int, Mesh> Meshes = new();
#endif


#if VAUDIO_C_SDK_IMPORTED
        private readonly Queue<Emitter> _pendingDestroy = new();
        private readonly Queue<Primitive> _pendingPrimitiveDestroy = new();
#endif


        internal static event Action OnUpdate;

        //properties
        public static bool Initialized => Instance != null && Instance.World != null;
        public World World { get; private set; }

        public static readonly Color32 VercidiumGreen = new(133, 255, 164, 255);

        public const int WorldExecutionOrder = -49990;
        public const int ListenerExecutionOrder = -49980;
        public const int PrimitiveExecutionOrder = -49970;
        public const int EmitterExecutionOrder = -49960;
        public const int DebuggerExecutionOrder = -49950;

        #region Air Absorption Variables

        public float Humidity
        {
            get => World == null
                ? throw new InvalidOperationException("Cannot access temperature when VAudio is not initialized.")
                : World.AirAbsorption.Humidity;
            set
            {
                if (World == null)
                    throw new InvalidOperationException("Cannot set temperature when VAudio is not initialized.");

                World.AirAbsorption.Humidity = value switch
                {
                    < 0f => throw new ArgumentOutOfRangeException(nameof(Humidity), value,
                        "Cannot set humidity to anything below zero. Please use any number from 0 to 1 only."),
                    > 1f => throw new ArgumentOutOfRangeException(nameof(Humidity), value,
                        "Cannot set humidity to anything above one. Please use any number from 0 to 1 only."),
                    _ => value
                };
            }
        }

        public float TemperatureCelsius
        {
            get => World == null
                ? throw new InvalidOperationException("Cannot access temperature when VAudio is not initialized.")
                : World.AirAbsorption.Temperature;
            set
            {
                if (World == null)
                    throw new InvalidOperationException("Cannot set temperature when VAudio is not initialized.");
                World.AirAbsorption.Temperature = value;
            }
        }

        public float TemperatureFahrenheit
        {
            get
            {
                if (World == null)
                    throw new InvalidOperationException("Cannot access temperature when VAudio is not initialized.");
                return World.AirAbsorption.Temperature * 1.8f + 32f;
            }
            set
            {
                if (World == null)
                    throw new InvalidOperationException("Cannot set temperature when VAudio is not initialized.");
                World.AirAbsorption.Temperature = (value - 32f) * (5f / 9f);
            }
        }

        public float TemperatureKelvin
        {
            get
            {
                if (World == null)
                    throw new InvalidOperationException("Cannot access temperature when VAudio is not initialized.");
                return World.AirAbsorption.Temperature + 273.15f;
            }
            set
            {
                if (World == null)
                    throw new InvalidOperationException("Cannot set temperature when VAudio is not initialized.");
                World.AirAbsorption.Temperature = value - 273.15f;
            }
        }

        public float PressurePascals
        {
            get => World == null
                ? throw new InvalidOperationException("Cannot access pressure when VAudio is not initialized.")
                : World.AirAbsorption.Pressure;
            set
            {
                if (World == null)
                    throw new InvalidOperationException("Cannot set pressure when VAudio is not initialized.");
                World.AirAbsorption.Pressure = value;
            }
        }

        public float PressureMillibars
        {
            get
            {
                if (World == null)
                    throw new InvalidOperationException("Cannot access pressure when VAudio is not initialized.");
                return World.AirAbsorption.Pressure / 100f;
            }
            set
            {
                if (World == null)
                    throw new InvalidOperationException("Cannot set pressure when VAudio is not initialized.");
                World.AirAbsorption.Pressure = value * 100f;
            }
        }

        //aka inHg
        public float PressureInchesMercury
        {
            get
            {
                if (World == null)
                    throw new InvalidOperationException("Cannot access pressure when VAudio is not initialized.");
                return World.AirAbsorption.Pressure / 3386f;
            }
            set
            {
                if (World == null)
                    throw new InvalidOperationException("Cannot set pressure when VAudio is not initialized.");
                World.AirAbsorption.Pressure = value * 3386f;
            }
        }

        #endregion

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != null && Instance != this)
            {
                VALogger.LogWarning(
                    $"Cannot start VAudio on GameObject '{gameObject.name}': another instance already exists.",
                    Instance.gameObject);
                Destroy(gameObject);
                return;
            }

            if (dontDestroyOnLoad) DontDestroyOnLoad(gameObject);
            VALogger.CurrentLogLevel = logLevel;
        }

        private void Start()
        {
            if (initializeOnStart) Initialize();
        }

        public void Initialize()
        {
            if (World != null)
            {
                VALogger.LogWarning("Cannot initialize VAudio: the SDK has already been initialized!");
                return;
            }

            VALogger.Log("Initializing Vercidium Audio...");

            var (min, max) = ToVAudioBounds(GetWorldBounds(ref worldCenter, ref worldSize));

            World = new World
            {
                Name = "VAWorld",

                EmittersOutsideTheWorldAreMuffled = emittersOutsideTheWorldAreMuffled,
                OcclusionRaysLoseEnergyFromWorldBounds = occlusionRaysLoseEnergyFromBounds,

                MaximumGroupedEAXCount = maxGroupedEaxCount,
                WorkItemCount = workItemCount,
                InverseSpeedOfSound = inverseSpeedOfSound,
                Epsilon = epsilon,
                ReferenceFrequencyLF = referenceFrequencyLF,
                ReferenceFrequencyHF = referenceFrequencyHF,
                Position = min,
                MaxBounds = max,

                CoordinateSystem = CoordinateSystem.Unity,
                LogCallback = VALogger.LogInternal,
                LogMemoryAllocationWarnings = logMemoryAllocations
            };

#if VAUDIO_C_SDK_IMPORTED
            LogSettings.Log = VALogger.LogInternal;
            LogSettings.Warn = VALogger.LogWarningInternal;
            LogSettings.Error = VALogger.LogErrorInternal;
#endif

            RegisterMaterials();

            VALogger.Log("Vercidium Audio has been initialized successfully!");
        }

        private void Update()
        {
            if (World == null) return;

            var shouldRun = HasActiveListener;
            if (shouldRun == _paused) _paused = !shouldRun;

            if (_paused) return;

            World.Update();
            OnUpdate?.Invoke();
#if VAUDIO_C_SDK_IMPORTED
            while (_pendingDestroy.Count > 0)
            {
                _pendingDestroy.Dequeue().Destroy();
                _emitterRemovalsInFlight--;
            }

            while (_pendingPrimitiveDestroy.Count > 0)
                _pendingPrimitiveDestroy.Dequeue().Destroy();
#endif
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (World == null) return;

            try
            {
                //we first tell the sdk to start the shutdown process
                World.PendingShutdown = true;

                //then we deregister all remaining emitters
                while (_emitters.Count > 0)
                {
                    var local = _emitters[^1];
                    DeregisterEmitter(ref local);
                }

                //then we deregister all remaining primitives
                while (_primitives.Count > 0)
                {
                    var local = _primitives[^1];
                    DeregisterPrimitive(ref local);
                }

#if VAUDIO_C_SDK_IMPORTED
                DestroyPendingRemovals();
                foreach (var mesh in Meshes.Values) mesh.Destroy();
#endif
            }
            finally
            {
                if (World != null)
                {
#if VAUDIO_C_SDK_IMPORTED
                    if (World.ThreadsRunning)
                        VALogger.LogWarning(
                            "The current VAWorld is being disposed while native threads are still running.");

                    World.Destroy();
#else
                    while (World.AreThreadsRunning)
                    {
                        World.Wait();
                        World.Update();
                    }

                    World.Dispose();
#endif
                    World = null;
                }
            }
        }

#if VAUDIO_C_SDK_IMPORTED
        private void DestroyPendingRemovals()
        {
            var expectedPrimitiveRemovals = _pendingPrimitiveDestroy.Count;
            var destroyedPrimitives = 0;

            World.Wait();

            while (RemovalsPending(destroyedPrimitives, expectedPrimitiveRemovals))
            {
                World.Update();

                while (_pendingDestroy.Count > 0)
                {
                    _pendingDestroy.Dequeue().Destroy();
                    _emitterRemovalsInFlight--;
                }

                destroyedPrimitives += DestroyPendingPrimitives(expectedPrimitiveRemovals - destroyedPrimitives);
                if (RemovalsPending(destroyedPrimitives, expectedPrimitiveRemovals)) World.Wait();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool RemovalsPending(int destroyedPrimitives, int expectedPrimitiveRemovals)
        {
            return _emitterRemovalsInFlight > 0 || destroyedPrimitives < expectedPrimitiveRemovals;
        }


        private int DestroyPendingPrimitives(int remainingAllowed)
        {
            var destroyed = 0;

            while (_pendingPrimitiveDestroy.Count > 0 && destroyed < remainingAllowed)
            {
                _pendingPrimitiveDestroy.Peek().Destroy();
                _pendingPrimitiveDestroy.Dequeue();
                destroyed++;
            }

            return destroyed;
        }
#endif

        #region Internal

        internal void RegisterEmitter(Emitter e)
        {
            if (World == null || e == null || _emitters.Contains(e)) return;

            VALogger.Log($"Registering emitter '{e.Name}'");
            World.AddEmitter(e);
            _emitters.Add(e);

            var listener = HasActiveListener ? VAListener.Instance.Emitter : null;
            if (listener == null) return;

            if (e == listener)
            {
                foreach (var other in _emitters)
                    if (other != e)
                        listener.AddTarget(other);
            }
            else
            {
                listener.AddTarget(e);
            }
        }

        internal void DeregisterEmitter(ref Emitter e)
        {
            if (e == null || !_emitters.Contains(e))
            {
                e = null;
                return;
            }

            VALogger.Log($"Deregistering emitter '{e.Name}'");
            _emitters.Remove(e);

            if (VAListener.Instance != null && VAListener.Instance.HasEmitter &&
                VAListener.Instance.Emitter.HasTarget(e))
                VAListener.Instance.Emitter.RemoveTarget(e);

#if VAUDIO_C_SDK_IMPORTED
            var pendingEmitter = e;
            pendingEmitter.OnRemoved = () => _pendingDestroy.Enqueue(pendingEmitter);
#endif

            if (World != null)
            {
#if VAUDIO_C_SDK_IMPORTED
                _emitterRemovalsInFlight++;
#endif
                World.RemoveEmitter(e);
            }

            e = null;
        }

        internal void RegisterPrimitive(Primitive p)
        {
            if (World == null || p == null || _primitives.Contains(p)) return;

            World.AddPrimitive(p);
            _primitives.Add(p);
        }

        private void RegisterMaterials()
        {
            if (World == null) return;

            foreach (var custom in Resources.LoadAll<VACustomMaterial>(string.Empty))
            {
                if (!_registeredMaterialIds.Add(custom.id) || World.HasMaterial((MaterialType)custom.id)) continue;
#if VAUDIO_C_SDK_IMPORTED
                var properties = World.CreateMaterial((MaterialType)custom.id);
                custom.Apply(properties);
#else
                var properties = new MaterialProperties();
                custom.Apply(properties);
                World.AddMaterial((MaterialType)custom.id, properties, ToNative(custom.color));
#endif
            }

            var seenDefaults = new HashSet<MaterialType>();
            foreach (var material in Resources.LoadAll<VADefaultMaterial>(string.Empty))
            {
                if (!seenDefaults.Add(material.materialType))
                {
                    VALogger.LogWarning(
                        $"More than one VAudio default override exists for {material.materialType}; only the first is used.");
                    continue;
                }

                var id = (int)material.materialType;
                if (!_registeredMaterialIds.Add(id) || !World.HasMaterial(material.materialType)) continue;
                material.Apply(World.GetMaterial(material.materialType));
#if VAUDIO_CSHARP_SDK_IMPORTED
                World.SetMaterialColor(material.materialType, ToNative(material.color));
#endif
            }
        }

        internal static void RefreshMaterial(int id, Action<MaterialProperties> apply)
        {
            if (apply == null) return;
#if UNITY_6000_4_OR_NEWER
            var worlds = FindObjectsByType<VAWorld>();
#else
            var worlds = FindObjectsByType<VAWorld>(FindObjectsSortMode.None);
#endif
            foreach (var audioWorld in worlds)
            {
                if (audioWorld.World == null || !audioWorld.World.HasMaterial((MaterialType)id)) continue;
                apply(audioWorld.World.GetMaterial((MaterialType)id));
#if VAUDIO_CSHARP_SDK_IMPORTED
                RefreshMaterialColor(audioWorld.World, id);
#endif
            }
        }

#if VAUDIO_CSHARP_SDK_IMPORTED
        private static void RefreshMaterialColor(World world, int id)
        {
            if (id >= 1000)
            {
                foreach (var material in Resources.LoadAll<VACustomMaterial>(string.Empty))
                {
                    if (material.id != id) continue;
                    world.SetMaterialColor((MaterialType)id, ToNative(material.color));
                    return;
                }
            }
            else
            {
                foreach (var material in Resources.LoadAll<VADefaultMaterial>(string.Empty))
                {
                    if ((int)material.materialType != id) continue;
                    world.SetMaterialColor((MaterialType)id, ToNative(material.color));
                    return;
                }
            }
        }
#endif

        internal void DeregisterPrimitive(ref Primitive p)
        {
            if (p == null || !_primitives.Remove(p))
            {
                p = null;
                return;
            }

            VALogger.Log("Deregistering primitive");

            World.RemovePrimitive(p);
#if VAUDIO_C_SDK_IMPORTED
            _pendingPrimitiveDestroy.Enqueue(p);
#endif
            p = null;
        }

        #endregion

        #region Public

        /// <summary>
        ///     Call this method whenever <see cref="worldCenter" /> and/or <see cref="worldSize" /> variables are changed.
        /// </summary>
        public void UpdateWorldBounds()
        {
            if (World == null) return;
            var (min, max) = ToVAudioBounds(GetWorldBounds(ref worldCenter, ref worldSize));
            World.Position = min;
            World.MaxBounds = max;
        }

        #endregion

        #region Editor

        private void OnValidate()
        {
            VALogger.CurrentLogLevel = logLevel;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = VercidiumGreen;
            Gizmos.DrawWireCube(worldCenter, worldSize);
            Gizmos.color = Color.white;
        }

        #endregion
    }
}