using System;
using System.Collections;
using UnityEngine;
using static VAudioUnity.Helpers;

#if VAUDIO_C_SDK_IMPORTED
using vaudionativewrapper;
using vaudionativewrapper.managed;
#endif

namespace VAudioUnity
{
    [RequireComponent(typeof(AudioListener))]
    [DefaultExecutionOrder(VAWorld.ListenerExecutionOrder)]
    [AddComponentMenu("Vercidium Audio/VA Listener")]

#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public partial class VAListener : VAEmitterBase
#else
    public class VAListener : VAEmitterBase
#endif
    {
        public static VAListener Instance { get; private set; }

#if !UNITY_6000_5_OR_NEWER
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            ReverbResultsUpdated = null;
        }
#endif

        internal static event Action ReverbResultsUpdated;

        internal static Emitter ActiveEmitter
        {
            get
            {
                var l = Instance;
                return l && l.HasEmitter ? l.Emitter : null;
            }
        }

        [Tooltip("Whether this listener groups targets to reduce the occlusion and permeation rays it casts.")]
        public bool targetClusteringEnabled;

        [Tooltip("Maximum distance between listener targets in the same cluster.")] [Min(0)]
        public float targetClusteringDistance = 5f;


        private AudioListener _mainListener;

        private void Awake()
        {
            _mainListener = GetComponent<AudioListener>();
        }

        protected override void OnDisable()
        {
            CancelPendingInit();
            VAWorld.OnUpdate -= OnUpdate;
            if (Instance != this) return;

            Instance = null;
            if (World != null)
            {
                if (World.World != null) World.World.OnReverbUpdated = null;
                var e = Emitter;
                World.DeregisterEmitter(ref e);
            }

            Emitter = null;
            World = null;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnValidate()
        {
            UpdateVariables();
        }

        protected override void Initialize()
        {
            if (Instance)
            {
                VALogger.Log(
                    $"'{Instance.name}' is the active listener; '{name}' will take over when it is disabled.",
                    gameObject);
                InitRoutine = StartCoroutine(ClaimWhenFree());
                return;
            }

            Claim();
        }

        private IEnumerator ClaimWhenFree()
        {
            yield return new WaitUntil(() => !Instance && VAWorld.Initialized);
            InitRoutine = null;
            Claim();
        }

        private void Claim()
        {
            VALogger.Log("Initializing listener...", gameObject);

            World = VAWorld.Instance;
            Instance = this;
            Emitter = CreateEmitter();

            UpdateVariables();
            World.RegisterEmitter(Emitter);
            World.World.OnReverbUpdated = () => ReverbResultsUpdated?.Invoke();

            VAWorld.OnUpdate += OnUpdate;
        }

        protected override Vector PositionToVector()
        {
            return new Vector(_mainListener.transform.position.x, _mainListener.transform.position.y,
                _mainListener.transform.position.z);
        }

        private Emitter CreateEmitter()
        {
            return new Emitter
            {
                Name = "Listener",
                Position = PositionToVector(),

                AffectsGroupedEAX = false,
                HasRelativeReverb = true
            };
        }

        /// <summary>
        ///     Call this whenever you change a variable. This makes sure it updates itself in the SDK.
        /// </summary>
        public void UpdateVariables()
        {
            ClampEmitterVariables();
            targetClusteringDistance = Clamp(targetClusteringDistance, 0f, float.MaxValue, 5f);
            ApplyEmitterVariables();

            if (!VAWorld.Initialized || !HasEmitter) return;
            Emitter.TargetClusteringEnabled = targetClusteringEnabled;
            Emitter.TargetClusteringDistance = targetClusteringDistance;
        }
    }
}