using UnityEditor;

namespace VAudioUnity.Editor
{
    [CanEditMultipleObjects]
    [CustomEditor(typeof(VAContinuousSource))]
    public class VAContinuousSourceEditor : VAEmitterEditor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawFoldout("Reverb", ref ReverbExpanded,
                nameof(VAContinuousSource.reverbRayCount),
                nameof(VAContinuousSource.reverbBounceCount),
                nameof(VAContinuousSource.reverbEnergyCap),
                nameof(VAContinuousSource.minReverbEnergy),
                nameof(VAContinuousSource.maxVolume),
                nameof(VAContinuousSource.maxEchogramTime),
                nameof(VAContinuousSource.echogramGranularity));

            DrawFoldout("Muffling", ref OcclusionExpanded,
                nameof(VAContinuousSource.occlusionRayCount),
                nameof(VAContinuousSource.occlusionBounceCount),
                nameof(VAContinuousSource.occlusionEnergyCap),
                nameof(VAContinuousSource.minOcclusionEnergy),
                nameof(VAContinuousSource.permeationRayCount),
                nameof(VAContinuousSource.permeationBounceCount),
                nameof(VAContinuousSource.permeationEnergyCap),
                nameof(VAContinuousSource.minPermeationEnergy));

            DrawFoldout("Ambient", ref AmbientExpanded,
                nameof(VAContinuousSource.ambientOcclusionRayCount),
                nameof(VAContinuousSource.ambientOcclusionBounceCount),
                nameof(VAContinuousSource.ambientOcclusionEnergyCap),
                nameof(VAContinuousSource.minAmbientOcclusionEnergy),
                nameof(VAContinuousSource.ambientPermeationRayCount),
                nameof(VAContinuousSource.ambientPermeationBounceCount),
                nameof(VAContinuousSource.ambientPermeationEnergyCap),
                nameof(VAContinuousSource.minAmbientPermeationEnergy));

            DrawFoldout("Clustering", ref ClusteringExpanded,
                nameof(VAContinuousSource.clusteringEnabled),
                nameof(VAContinuousSource.clusteringDistance));

            DrawFoldout("Advanced", ref AdvancedExpanded,
                nameof(VAContinuousSource.trailRefreshCount),
                nameof(VAContinuousSource.refreshDistanceThreshold),
                nameof(VAContinuousSource.clampPosition));

            serializedObject.ApplyModifiedProperties();
        }
    }
}