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
    [DefaultExecutionOrder(VAWorld.EmitterExecutionOrder)]
    public abstract class VAEmitterBase : MonoBehaviour
    {
        protected Coroutine InitRoutine;

        protected VAWorld World;
        private Emitter _emitter;

        public Emitter Emitter
        {
            get => _emitter ??
                   throw new InvalidOperationException(
                       "Cannot access the emitter when it hasn't been initialized yet.");
            protected set => _emitter = value;
        }

        public bool HasEmitter => _emitter != null;

        //feel free to override the name using one of the sources as the base class
        // ReSharper disable once MemberCanBeProtected.Global
        public virtual string Name => name;


        protected void OnEnable()
        {
            if (VAWorld.Initialized) Initialize();
            else InitRoutine = StartCoroutine(WaitForWorldInit());
        }

        protected virtual void OnDisable()
        {
            CancelPendingInit();
            VAWorld.OnUpdate -= OnUpdate;
            if (World == null || _emitter == null) return;

            World.DeregisterEmitter(ref _emitter);
            _emitter = null;
            World = null;
        }


        protected void ClampEmitterVariables()
        {
            reverbRayCount = Clamp(reverbRayCount);
            reverbBounceCount = Clamp(reverbBounceCount);
            reverbEnergyCap = Clamp(reverbEnergyCap, float.Epsilon, 1f, 0.15f);
            minReverbEnergy = Clamp(minReverbEnergy, 0f, 1f, 0.01f);
            maxEchogramTime = Clamp(maxEchogramTime, 1);
            echogramGranularity = Clamp(echogramGranularity, 1);
            occlusionRayCount = Clamp(occlusionRayCount);
            occlusionBounceCount = Clamp(occlusionBounceCount);
            occlusionEnergyCap = Clamp(occlusionEnergyCap, 0f, float.MaxValue, 0.15f);
            minOcclusionEnergy = Clamp(minOcclusionEnergy, 0f, 1f, 0.01f);
            permeationRayCount = Clamp(permeationRayCount);
            permeationBounceCount = Clamp(permeationBounceCount);
            permeationEnergyCap = Clamp(permeationEnergyCap, 0f, float.MaxValue, 0.15f);
            minPermeationEnergy = Clamp(minPermeationEnergy, 0f, 1f, 0.01f);
            ambientOcclusionRayCount = Clamp(ambientOcclusionRayCount);
            ambientOcclusionBounceCount = Clamp(ambientOcclusionBounceCount);
            ambientOcclusionEnergyCap = Clamp(ambientOcclusionEnergyCap, 0f, float.MaxValue, 0.15f);
            minAmbientOcclusionEnergy = Clamp(minAmbientOcclusionEnergy, 0f, 1f, 0.01f);
            ambientPermeationRayCount = Clamp(ambientPermeationRayCount);
            ambientPermeationBounceCount = Clamp(ambientPermeationBounceCount);
            ambientPermeationEnergyCap = Clamp(ambientPermeationEnergyCap, 0f, float.MaxValue, 0.15f);
            minAmbientPermeationEnergy = Clamp(minAmbientPermeationEnergy, 0f, 1f, 0.01f);
            trailRefreshCount = Clamp(trailRefreshCount);
            refreshDistanceThreshold = Clamp(refreshDistanceThreshold, 0f, float.MaxValue, 1f);
        }

        protected void ApplyEmitterVariables()
        {
            if (!HasEmitter) return;
            Emitter.ReverbRayCount = reverbRayCount;
            Emitter.ReverbBounceCount = reverbBounceCount;
            Emitter.ReverbEnergyCap = reverbEnergyCap;
            Emitter.MinimumReverbEnergy = minReverbEnergy;
            Emitter.MaxEchogramTime = maxEchogramTime;
            Emitter.EchogramGranularity = echogramGranularity;
            Emitter.OcclusionRayCount = occlusionRayCount;
            Emitter.OcclusionBounceCount = occlusionBounceCount;
            Emitter.OcclusionEnergyCap = occlusionEnergyCap;
            Emitter.MinimumOcclusionEnergy = minOcclusionEnergy;
            Emitter.PermeationRayCount = permeationRayCount;
            Emitter.PermeationBounceCount = permeationBounceCount;
            Emitter.PermeationEnergyCap = permeationEnergyCap;
            Emitter.MinimumPermeationEnergy = minPermeationEnergy;
            Emitter.AmbientOcclusionRayCount = ambientOcclusionRayCount;
            Emitter.AmbientOcclusionBounceCount = ambientOcclusionBounceCount;
            Emitter.AmbientOcclusionEnergyCap = ambientOcclusionEnergyCap;
            Emitter.MinimumAmbientOcclusionEnergy = minAmbientOcclusionEnergy;
            Emitter.AmbientPermeationRayCount = ambientPermeationRayCount;
            Emitter.AmbientPermeationBounceCount = ambientPermeationBounceCount;
            Emitter.AmbientPermeationEnergyCap = ambientPermeationEnergyCap;
            Emitter.MinimumAmbientPermeationEnergy = minAmbientPermeationEnergy;
            Emitter.TrailRefreshCount = trailRefreshCount;
            Emitter.RefreshDistanceThreshold = refreshDistanceThreshold;
            Emitter.ClampPosition = clampPosition;
        }

        protected void CancelPendingInit()
        {
            if (InitRoutine == null) return;
            StopCoroutine(InitRoutine);
            InitRoutine = null;
        }

        private IEnumerator WaitForWorldInit()
        {
            yield return new WaitUntil(() => VAWorld.Initialized);
            InitRoutine = null;
            Initialize();
        }

        protected virtual void Initialize()
        {
            World = VAWorld.Instance;

            _emitter = new Emitter
            {
                Name = Name,
                Position = PositionToVector(),
                AffectsGroupedEAX = true
            };

            World.RegisterEmitter(_emitter);

            VAWorld.OnUpdate += OnUpdate;
        }

        protected void OnUpdate()
        {
            if (_emitter == null || !transform.hasChanged) return;

            _emitter.Position = PositionToVector();
            transform.hasChanged = false;
        }

        protected virtual Vector PositionToVector()
        {
            return new Vector(transform.position.x, transform.position.y, transform.position.z);
        }

        #region Inspector Fields

        [Tooltip("Number of reverb rays to cast")] [Min(0)]
        public int reverbRayCount = 128;

        [Tooltip("Number of bounces per reverb ray")] [Min(0)]
        public int reverbBounceCount = 64;

        [Tooltip("The percentage of returning energy required for reverb to be at full volume.")]
        [Range(float.Epsilon, 1)]
        public float reverbEnergyCap = 0.15f;

        [Tooltip("Optimisation field - reverb rays will stop bouncing when their energy drops below this threshold")]
        [Range(0, 1)]
        public float minReverbEnergy = 0.01f;

        [Space(10)]
        [Tooltip(
            "How long (in milliseconds) the echogram records data for. Returning reverb rays after this period will be ignored")]
        [Min(1)]
        public int maxEchogramTime = 5000;

        [Tooltip("The length (in milliseconds) of each entry in the echogram")] [Min(1)]
        public int echogramGranularity = 50;


        [Tooltip("Number of occlusion rays to cast")] [Min(0)]
        public int occlusionRayCount = 1024;

        [Tooltip("Maximum number of bounces per occlusion ray")] [Min(0)]
        public int occlusionBounceCount = 8;

        [Tooltip(
            "The percentage of occlusion energy required for this emitter to be at full volume. Defaults to 15% of the other emitter's OcclusionRayCount. This field does nothing if a custom GainFormula is provided.")]
        [Min(0)]
        public float occlusionEnergyCap = 0.15f;

        [Tooltip(
            "Optimisation field - occlusion rays will stop bouncing when their low-frequency energy drops below this threshold")]
        [Range(0, 1)]
        public float minOcclusionEnergy = 0.01f;

        [Space(10)] [Tooltip("Number of permeation rays to cast")] [Min(0)]
        public int permeationRayCount = 128;

        [Tooltip("Number of bounces per permeation ray")] [Min(0)]
        public int permeationBounceCount = 3;

        [Tooltip(
            "The percentage of permeation energy required for this emitter to be at full volume. " +
            "Defaults to 15% of the other emitter's PermeationRayCount * PermeationBounceCount. " +
            "This field does nothing if a custom GainFormula is provided.")]
        [Min(0)]
        public float permeationEnergyCap = 0.15f;

        [Tooltip(
            "Optimisation field - permeation rays will stop bouncing when their energy drops below this threshold")]
        [Range(0, 1)]
        public float minPermeationEnergy = 0.01f;


        [Tooltip(
            "Number of ambient occlusion rays to cast")]
        [Min(0)]
        public int ambientOcclusionRayCount = 512;

        [Tooltip("Number of bounces per ambient occlusion ray")] [Min(0)]
        public int ambientOcclusionBounceCount = 8;

        [Tooltip("The percentage of occlusion energy required for ambience to be at full volume.")] [Min(0)]
        public float ambientOcclusionEnergyCap = 0.15f;

        [Tooltip(
            "Optimisation field - ambient occlusion rays will stop bouncing when their low-frequency energy drops below this threshold")]
        [Range(0, 1)]
        public float minAmbientOcclusionEnergy = 0.01f;

        [Space(10)]
        [Tooltip(
            "Number of ambient permeation rays to cast")]
        [Min(0)]
        public int ambientPermeationRayCount = 128;

        [Tooltip("Number of bounces per ambient permeation ray")] [Min(0)]
        public int ambientPermeationBounceCount = 3;

        [Tooltip("The percentage of permeation energy required for ambience to be at full volume.")] [Min(0)]
        public float ambientPermeationEnergyCap = 0.15f;

        [Tooltip(
            "Optimisation field - ambient permeation rays will stop permeating when their energy drops below this threshold")]
        [Range(0, 1)]
        public float minAmbientPermeationEnergy = 0.01f;


        [Tooltip(
            "Controls the number of trails that are 'refreshed' each frame." +
            "\nRefreshing a trail involves re-casting the first ray, and if it hits a different position than last time, the entire trail will be trimmed and recalculated." +
            "\nRefreshDistanceThreshold controls the allowed distance between new and old bounce positions.")]
        [Min(0)]
        public int trailRefreshCount = 16;

        [Tooltip(
            "The allowed distance between new and old bounce positions when refreshing trails. See TrailRefreshCount for more information.")]
        [Min(0)]
        public float refreshDistanceThreshold = 1f;

        [Tooltip("Whether to clamp this emitter's position within the world bounds.")]
        public bool clampPosition = true;

        #endregion
    }
}