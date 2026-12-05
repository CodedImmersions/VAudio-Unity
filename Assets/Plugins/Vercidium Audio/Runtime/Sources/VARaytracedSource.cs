using UnityEngine;
using static VAudioUnity.Helpers;

#if VAUDIO_C_SDK_IMPORTED
using vaudionativewrapper.managed;
using EAXReverb = vaudionativewrapper.managed.EAXReverb;
#endif

namespace VAudioUnity
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    [AddComponentMenu("Vercidium Audio/Sources/VA Raytraced Source")]
    public unsafe class VARaytracedSource : VARaytracedEmitterBase
    {
        [Tooltip("Whether this emitter's EAX is blended into the GroupedEAX list.")]
        public bool affectsGroupedEax = true;

        [Tooltip("Whether this emitter uses the listener's reverb instead of its own.")]
        public bool useListenerReverb;

        [Tooltip("Whether this emitter is kept alive while its reverb tail continues to play.")]
        public bool keepReverbTailAlive = true;

        private AudioLowPassFilter _lpf;
        private AudioReverbFilter _reverbFilter;
        private AudioSource _source;

        private void Awake()
        {
            _lpf = gameObject.AddComponent<AudioLowPassFilter>();
            _reverbFilter = gameObject.AddComponent<AudioReverbFilter>();
            _source = GetComponent<AudioSource>();

            _lpf.lowpassResonanceQ = 0.707f;
            _lpf.enabled = false;
            _reverbFilter.reverbPreset = AudioReverbPreset.Off;
        }

        protected override void OnDisable()
        {
            VAListener.ReverbResultsUpdated -= OnReverbResultsUpdated;
            if (HasEmitter && World && World.World != null)
            {
                Emitter.OnRaytracingComplete = null;
                Emitter.OnRaytracedByAnotherEmitter = null;
            }

            base.OnDisable();

            _source.volume = maxVolume;
            _lpf.enabled = false;
            _reverbFilter.reverbPreset = AudioReverbPreset.Off;
        }

        protected override void OnValidate()
        {
            if (!Application.isPlaying) maxVolume = GetComponent<AudioSource>().volume;
            UpdateVariables();
        }

        protected override void Initialize()
        {
            base.Initialize();

            UpdateVariables();
            Emitter.OnRaytracingComplete = UpdateReverb;
            Emitter.OnRaytracedByAnotherEmitter = OnRaytracedByAnotherEmitter;
            VAListener.ReverbResultsUpdated += OnReverbResultsUpdated;
            UpdateReverb();
            UpdateListenerFilter();
        }

        private void OnReverbResultsUpdated()
        {
            UpdateReverb();
            UpdateListenerFilter();
        }

        private void OnRaytracedByAnotherEmitter(Emitter other)
        {
            var listener = VAListener.ActiveEmitter;
#if VAUDIO_C_SDK_IMPORTED
            if (other == null || listener == null || other.native != listener.native) return;
#else
            if (other == null || listener == null || other != listener) return;
#endif
            UpdateListenerFilter();
        }

        private void UpdateListenerFilter()
        {
            var listener = VAListener.ActiveEmitter;
            if (listener == null || !HasEmitter) return;
            if (!listener.HasRaytracedTarget(Emitter))
            {
                _lpf.enabled = false;
                _source.volume = maxVolume;
                return;
            }

            var filter = listener.GetTargetFilter(Emitter);
            if (filter == null) return;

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

        private void UpdateReverb()
        {
            if (!_reverbFilter || !HasEmitter || !World || World.World == null)
            {
                if (_reverbFilter) _reverbFilter.reverbPreset = AudioReverbPreset.Off;
                return;
            }

            EAXReverb eax;
            if (useListenerReverb)
            {
                var listener = VAListener.ActiveEmitter;
                if (listener == null)
                {
                    _reverbFilter.reverbPreset = AudioReverbPreset.Off;
                    return;
                }

                eax = listener.EAX;
            }
            else
            {
                var groupedEax = World.World.GroupedEAX;
                if (!groupedEax.TryGetAt(Emitter.GroupedEAXIndex, out eax))
                {
                    _reverbFilter.reverbPreset = AudioReverbPreset.Off;
                    return;
                }
            }

#if VAUDIO_C_SDK_IMPORTED
            if (eax.native == null)
#else
            if (eax == null)
#endif
            {
                _reverbFilter.reverbPreset = AudioReverbPreset.Off;
                return;
            }

            _reverbFilter.reverbPreset = AudioReverbPreset.User;
            ApplyReverb(ref _reverbFilter, ref eax);
        }

        /// <summary>
        ///     Call this whenever you change a variable. This makes sure it updates itself in the SDK.
        /// </summary>
        public void UpdateVariables()
        {
            ClampEmitterVariables();
            UpdateSourceVariables();
            ApplyEmitterVariables();

            if (!VAWorld.Initialized || !HasEmitter) return;
            Emitter.MaxVolume = maxVolume;
            Emitter.KeepReverbTailAlive = keepReverbTailAlive;
            Emitter.AffectsGroupedEAX = affectsGroupedEax;

            UpdateReverb();
            UpdateListenerFilter();
        }
    }
}