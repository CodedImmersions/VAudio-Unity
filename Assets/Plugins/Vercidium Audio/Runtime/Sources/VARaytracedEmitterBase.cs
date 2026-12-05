using UnityEngine;
using static VAudioUnity.Helpers;

namespace VAudioUnity
{
    public abstract class VARaytracedEmitterBase : VAEmitterBase
    {
        [Tooltip("The loudest linear volume (0–1) this source will be played at by the consuming application.")]
        [Range(0, 1)]
        public float maxVolume = 1f;

        [Tooltip("Whether this emitter can share rays with nearby emitters that also have clustering enabled.")]
        public bool clusteringEnabled;

        [Tooltip("Maximum distance from this emitter to a cluster centre.")] [Min(0)]
        public float clusteringDistance = 5f;

        protected void Reset()
        {
            reverbRayCount = 0;
            reverbBounceCount = 0;
            occlusionRayCount = 0;
            occlusionBounceCount = 0;
            permeationRayCount = 0;
            permeationBounceCount = 0;
            ambientOcclusionRayCount = 0;
            ambientOcclusionBounceCount = 0;
            ambientPermeationRayCount = 0;
            ambientPermeationBounceCount = 0;
        }

        protected virtual void OnValidate()
        {
            ClampEmitterVariables();
            UpdateSourceVariables();
        }

        protected override void Initialize()
        {
            base.Initialize();
            ClampEmitterVariables();
            ApplyEmitterVariables();
            UpdateSourceVariables();
        }

        protected void UpdateSourceVariables()
        {
            maxVolume = Clamp(maxVolume, 0f, 1f, 1f);
            clusteringDistance = Clamp(clusteringDistance, 0f, float.MaxValue, 5f);

            if (!HasEmitter) return;
            Emitter.ClusteringEnabled = clusteringEnabled;
            Emitter.ClusteringDistance = clusteringDistance;
        }
    }
}