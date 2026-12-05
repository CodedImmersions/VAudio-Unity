using UnityEditor;

namespace VAudioUnity.Editor
{
    [CanEditMultipleObjects]
    [CustomEditor(typeof(VARaytracedSource))]
    public class VARaytracedSourceEditor : VAEmitterEditor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawFoldout("Reverb", ref ReverbExpanded,
                nameof(VARaytracedSource.reverbRayCount),
                nameof(VARaytracedSource.reverbBounceCount),
                nameof(VARaytracedSource.reverbEnergyCap),
                nameof(VARaytracedSource.minReverbEnergy),
                nameof(VARaytracedSource.maxVolume),
                nameof(VARaytracedSource.maxEchogramTime),
                nameof(VARaytracedSource.echogramGranularity),
                nameof(VARaytracedSource.affectsGroupedEax),
                nameof(VARaytracedSource.keepReverbTailAlive),
                nameof(VARaytracedSource.useListenerReverb));

            DrawFoldout("Muffling", ref OcclusionExpanded,
                nameof(VARaytracedSource.occlusionRayCount),
                nameof(VARaytracedSource.occlusionBounceCount),
                nameof(VARaytracedSource.occlusionEnergyCap),
                nameof(VARaytracedSource.minOcclusionEnergy),
                nameof(VARaytracedSource.permeationRayCount),
                nameof(VARaytracedSource.permeationBounceCount),
                nameof(VARaytracedSource.permeationEnergyCap),
                nameof(VARaytracedSource.minPermeationEnergy));

            DrawFoldout("Ambient", ref AmbientExpanded,
                nameof(VARaytracedSource.ambientOcclusionRayCount),
                nameof(VARaytracedSource.ambientOcclusionBounceCount),
                nameof(VARaytracedSource.ambientOcclusionEnergyCap),
                nameof(VARaytracedSource.minAmbientOcclusionEnergy),
                nameof(VARaytracedSource.ambientPermeationRayCount),
                nameof(VARaytracedSource.ambientPermeationBounceCount),
                nameof(VARaytracedSource.ambientPermeationEnergyCap),
                nameof(VARaytracedSource.minAmbientPermeationEnergy));

            DrawFoldout("Clustering", ref ClusteringExpanded,
                nameof(VARaytracedSource.clusteringEnabled),
                nameof(VARaytracedSource.clusteringDistance));

            DrawFoldout("Advanced", ref AdvancedExpanded,
                nameof(VARaytracedSource.trailRefreshCount),
                nameof(VARaytracedSource.refreshDistanceThreshold),
                nameof(VARaytracedSource.clampPosition));

            serializedObject.ApplyModifiedProperties();
        }
    }
}