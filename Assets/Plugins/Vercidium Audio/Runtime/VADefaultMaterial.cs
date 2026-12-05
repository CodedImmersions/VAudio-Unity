using System.Linq;
using UnityEngine;
using static VAudioUnity.Helpers;

#if VAUDIO_C_SDK_IMPORTED
using vaudionativewrapper;
using vaudionativewrapper.managed;
#endif

namespace VAudioUnity
{
    [HelpURL("https://vercidium.com/docs/overview/materials")]
    public class VADefaultMaterial : ScriptableObject
    {
        public MaterialType materialType = MaterialType.Concrete;
        [SerializeField] [HideInInspector] internal bool initializedFromDefaults;

        [Tooltip("The color of the material in the debug window. Used in development builds only.")]
        public Color32 color = VAWorld.VercidiumGreen;


        [Header("Properties")]
        [Tooltip("Percentage of low-frequency energy that is lost on each bounce (0.0 to 1.0).")]
        [Range(0, 1)]
        public float absorptionLF;

        [Tooltip("Percentage of high-frequency energy that is lost on each bounce (0.0 to 1.0).")] [Range(0, 1)]
        public float absorptionHF;

        [Tooltip(
            "Scattering strength (0.0 to 1.0), where 0.0 has no scattering and 1.0 skews the ray reflection direction by up to 90 degrees.")]
        [Range(0, 1)]
        public float scattering;

        [Tooltip(
            "How many meters a ray must travel through a primitive before it loses all low-frequency energy (0.0 or greater).")]
        [Min(0)]
        public float transmissionLF;

        [Tooltip(
            "How many meters a ray must travel through a primitive before it loses all high-frequency energy (0.0 or greater).")]
        [Min(0)]
        public float transmissionHF;

        [Tooltip(
            "Percentage of low-frequency energy lost when a ray touches a Plane, Disk, Triangle, Line, non-watertight Mesh, non-enclosed Polygon or open Path primitive, " +
            "instead of calculating how long the ray spent inside it (0.0 to 1.0).")]
        [Range(0, 1)]
        public float flatTransmissionLF;

        [Tooltip(
            "Percentage of high-frequency energy lost when a ray touches a Plane, Disk, Triangle, Line, non-watertight Mesh, non-enclosed Polygon or open Path primitive, " +
            "instead of calculating how long the ray spent inside it (0.0 to 1.0).")]
        [Range(0, 1)]
        public float flatTransmissionHF;

        private void OnValidate()
        {
            if (!Resources.FindObjectsOfTypeAll<VADefaultMaterial>().Contains(this))
                Debug.LogError(
                    $"VAudio Material '{name}' MUST be in the Resources folder to be counted as a custom material!",
                    this);
            if (Application.isPlaying) VAWorld.RefreshMaterial((int)materialType, Apply);
        }


        internal void Apply(MaterialProperties p)
        {
            p.AbsorptionLF = absorptionLF;
            p.AbsorptionHF = absorptionHF;

            p.Scattering = scattering;

            p.TransmissionLF = Mathf.Max(0.001f, transmissionLF);
            p.TransmissionHF = Mathf.Max(0.001f, transmissionHF);
            p.FlatTransmissionLF = flatTransmissionLF;
            p.FlatTransmissionHF = flatTransmissionHF;

#if VAUDIO_C_SDK_IMPORTED
            p.Color = ToNative(color);
#endif
        }
    }
}