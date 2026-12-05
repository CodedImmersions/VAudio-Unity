using UnityEngine;

namespace VAudioUnity
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Vercidium Audio/Sources/VA Continuous Source")]
    public class VAContinuousSource : VARaytracedEmitterBase
    {
        protected override void OnValidate()
        {
            UpdateVariables();
        }

        /// <summary>
        ///     Call this whenever you change a variable. This makes sure it updates itself in the SDK.
        /// </summary>
        public void UpdateVariables()
        {
            ClampEmitterVariables();
            ApplyEmitterVariables();
            UpdateSourceVariables();
        }
    }
}