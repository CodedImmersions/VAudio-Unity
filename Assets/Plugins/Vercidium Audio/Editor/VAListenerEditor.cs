using UnityEditor;

namespace VAudioUnity.Editor
{
    [CanEditMultipleObjects]
    [CustomEditor(typeof(VAListener))]
    public class VAListenerEditor : VAEmitterEditor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawFoldout("Reverb", ref ReverbExpanded,
                nameof(VAListener.reverbRayCount),
                nameof(VAListener.reverbBounceCount),
                nameof(VAListener.reverbEnergyCap),
                nameof(VAListener.minReverbEnergy),
                nameof(VAListener.maxEchogramTime),
                nameof(VAListener.echogramGranularity));

            DrawFoldout("Muffling", ref OcclusionExpanded,
                nameof(VAListener.occlusionRayCount),
                nameof(VAListener.occlusionBounceCount),
                nameof(VAListener.occlusionEnergyCap),
                nameof(VAListener.minOcclusionEnergy),
                nameof(VAListener.permeationRayCount),
                nameof(VAListener.permeationBounceCount),
                nameof(VAListener.permeationEnergyCap),
                nameof(VAListener.minPermeationEnergy));

            DrawFoldout("Ambient", ref AmbientExpanded,
                nameof(VAListener.ambientOcclusionRayCount),
                nameof(VAListener.ambientOcclusionBounceCount),
                nameof(VAListener.ambientOcclusionEnergyCap),
                nameof(VAListener.minAmbientOcclusionEnergy),
                nameof(VAListener.ambientPermeationRayCount),
                nameof(VAListener.ambientPermeationBounceCount),
                nameof(VAListener.ambientPermeationEnergyCap),
                nameof(VAListener.minAmbientPermeationEnergy));

            DrawFoldout("Clustering", ref ClusteringExpanded,
                nameof(VAListener.targetClusteringEnabled),
                nameof(VAListener.targetClusteringDistance));

            DrawFoldout("Advanced", ref AdvancedExpanded,
                nameof(VAListener.trailRefreshCount),
                nameof(VAListener.refreshDistanceThreshold),
                nameof(VAListener.clampPosition));

            serializedObject.ApplyModifiedProperties();
        }
    }
}