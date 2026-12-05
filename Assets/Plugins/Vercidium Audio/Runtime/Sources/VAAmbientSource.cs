using System.Collections;
using UnityEngine;
using static VAudioUnity.Helpers;

namespace VAudioUnity
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Vercidium Audio/Sources/VA Ambient Source")]
    [RequireComponent(typeof(AudioSource))]
    public unsafe class VAAmbientSource : MonoBehaviour
    {
        [Range(0, 1)] public float maxVolume = 1f;
        private Coroutine _initRoutine;
        private AudioLowPassFilter _lpf;

        private AudioSource _source;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _lpf = gameObject.AddComponent<AudioLowPassFilter>();

            _lpf.lowpassResonanceQ = 0.707f;
            _lpf.enabled = false;
        }

        private void OnEnable()
        {
            if (VAWorld.Initialized) Initialize();
            else _initRoutine = StartCoroutine(WaitForWorldInit());
        }

        private void OnDisable()
        {
            if (_initRoutine != null)
            {
                StopCoroutine(_initRoutine);
                _initRoutine = null;
            }

            VAWorld.OnUpdate -= OnUpdate;
            _source.volume = maxVolume;
            _lpf.enabled = false;
        }

        private void OnValidate()
        {
            if (!Application.isPlaying) maxVolume = GetComponent<AudioSource>().volume;
            UpdateVariables();
        }

        private IEnumerator WaitForWorldInit()
        {
            yield return new WaitUntil(() => VAWorld.Initialized);
            _initRoutine = null;
            Initialize();
        }

        private void Initialize()
        {
            UpdateVariables();
            VAWorld.OnUpdate += OnUpdate;

            _source.spatialBlend = 0f;
        }

        private void OnUpdate()
        {
            if (!VAListener.Instance || !VAListener.Instance.HasEmitter) return;

            var filter = VAListener.Instance.Emitter.AmbientFilter;
            if (filter == null) return;

#if VAUDIO_C_SDK_IMPORTED
            var gainHF = Clamp(filter->gainHF, 0f, 1f, 1f);
            var gainLF = Clamp(filter->gainLF, 0f, 1f, 1f);
#else
            var gainHF = Clamp(filter.GainHF, 0f, 1f, 1f);
            var gainLF = Clamp(filter.GainLF, 0f, 1f, 1f);
#endif
            _lpf.enabled = gainHF < 0.999f;
            _lpf.cutoffFrequency = Mathf.Lerp(500f, 22000f, gainHF);
            _source.volume = gainLF * maxVolume;
        }

        /// <summary>
        ///     Call this whenever you change a variable. This makes sure it updates itself in the SDK.
        /// </summary>
        public void UpdateVariables()
        {
            maxVolume = Clamp(maxVolume, 0f, 1f, 1f);
        }
    }
}