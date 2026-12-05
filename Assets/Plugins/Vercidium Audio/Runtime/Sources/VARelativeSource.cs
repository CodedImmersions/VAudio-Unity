using System.Collections;
using UnityEngine;
using static VAudioUnity.Helpers;

namespace VAudioUnity
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Vercidium Audio/Sources/VA Relative Source")]
    [RequireComponent(typeof(AudioSource))]
    public unsafe class VARelativeSource : MonoBehaviour
    {
        public VAEmitterBase target;
        [Range(0, 1)] public float maxVolume = 1f;
        private Coroutine _initRoutine;
        private VAEmitterBase _lastTarget;
        private AudioLowPassFilter _lpf;
        private AudioReverbFilter _reverbFilter;

        private AudioSource _source;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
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
            TeardownComponents();
            _lastTarget = null;
        }

        private void OnValidate()
        {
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
            ConfigureForTarget();
            VAWorld.OnUpdate += OnUpdate;
        }

        private void OnUpdate()
        {
            if (!_source || !VAListener.Instance) return;
            if (target != _lastTarget) ConfigureForTarget();
            if (!target) return;

            switch (target)
            {
                case VAListener when _reverbFilter:
                    ApplyListenerEAX();
                    break;
                case VAContinuousSource when _lpf:
                    ApplyContinuousMuffling();
                    break;
            }
        }

        /// <summary>
        ///     Call this whenever you change a variable. This makes sure it updates itself in the SDK.
        /// </summary>
        public void UpdateVariables()
        {
            maxVolume = Clamp(maxVolume, 0f, 1f, 1f);
        }

        private void ConfigureForTarget()
        {
            TeardownComponents();
            _lastTarget = target;

            switch (target)
            {
                case VAListener:
                    _reverbFilter = gameObject.AddComponent<AudioReverbFilter>();
                    _reverbFilter.reverbPreset = AudioReverbPreset.User;
                    break;
                case VAContinuousSource:
                    _lpf = gameObject.AddComponent<AudioLowPassFilter>();
                    _lpf.lowpassResonanceQ = 0.707f;
                    _lpf.enabled = false;
                    break;
            }
        }

        private void TeardownComponents()
        {
            if (_reverbFilter)
            {
                Destroy(_reverbFilter);
                _reverbFilter = null;
            }

            if (_lpf)
            {
                Destroy(_lpf);
                _lpf = null;
                _source.volume = maxVolume;
            }
        }

        private void ApplyListenerEAX()
        {
            if (!target.HasEmitter) return;

            var eax = target.Emitter.EAX;
#if VAUDIO_C_SDK_IMPORTED
            if (eax.native == null) return;
#else
            if (eax == null) return;
#endif
            ApplyReverb(ref _reverbFilter, ref eax);
        }

        private void ApplyContinuousMuffling()
        {
            if (!target.HasEmitter || !VAListener.Instance.HasEmitter) return;

            var listenerEmitter = VAListener.Instance.Emitter;
            if (!listenerEmitter.HasRaytracedTarget(target.Emitter)) return;

            var filter = listenerEmitter.GetTargetFilter(target.Emitter);

#if VAUDIO_C_SDK_IMPORTED
            var gainLF = Clamp(filter->gainLF, 0f, 1f, 1f);
            var gainHF = Clamp(filter->gainHF, 0f, 1f, 1f);
#else
            var gainLF = Clamp(filter.GainLF, 0f, 1f, 1f);
            var gainHF = Clamp(filter.GainHF, 0f, 1f, 1f);
#endif
            _lpf.enabled = gainHF < 0.999f;
            _lpf.cutoffFrequency = Mathf.Lerp(500f, 22000f, gainHF);
            _source.volume = gainLF * maxVolume;
        }
    }
}