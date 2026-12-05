using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;
#if VAUDIO_C_SDK_IMPORTED
using vaudionativewrapper;
using ProcessedReverb = vaudionativewrapper.managed.ProcessedReverb;
using Version = vaudionativewrapper.managed.Version;
#endif

namespace VAudioUnity
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Vercidium Audio/VA Debugger")]
    [DefaultExecutionOrder(VAWorld.DebuggerExecutionOrder)]
    public class VADebugger : MonoBehaviour
    {
        private const float PanelWidth = 300f;
        private const float RowHeight = 16f;

        [Header("Debug Window")] [Tooltip("Enable the native debug window. This is available only with a dev SDK.")]
        public bool showDebugWindow;

        [Header("Debug Stats")] public bool showDebugStats = true;

        public VADebuggerCorner corner = VADebuggerCorner.TopLeft;
        public Vector2 offset = new(8, 8);
        public bool showWorldTimings = true;
        public bool showListenerReverb = true;
        private readonly double?[] _reverbValues = new double?[7];

        private readonly double?[] _timingValues = new double?[9];
        private bool _cameraStateKnown;
        private float _lastCameraPitch;
        private Vector3 _lastCameraPosition;
        private float _lastCameraYaw;
        private bool _lastRenderingEnabled;
        private bool _renderingStateKnown;
        private bool _reverbExpanded = true;
        private bool _timingsExpanded = true;

        private VAWorld _world;

        public bool IsDevSdkActive { get; private set; }

#if VAUDIO_C_SDK_IMPORTED
        private static bool HasDevSdk => VAWorld.Initialized && !Version.IsProduction;
#else
        // ReSharper disable once RedundantLogicalConditionalExpressionOperand
        private static bool HasDevSdk => VAWorld.Initialized && !VercidiumAudio.IsProduction;
#endif
        private static Transform _listener => VAListener.Instance?.transform;

        private void Start()
        {
            if (!VAWorld.Instance)
            {
                Debug.LogWarning($"No {nameof(VAWorld)} is currently active yet.", this);
                enabled = false;
                return;
            }

            _world = VAWorld.Instance;
            IsDevSdkActive = HasDevSdk;

            if (IsDevSdkActive)
            {
                _world.World.RenderingEnabled = showDebugWindow;
                _renderingStateKnown = true;
                _lastRenderingEnabled = showDebugWindow;
                if (showDebugWindow) _world.World.FieldOfView = 90f * Mathf.Deg2Rad;
            }
        }

        private void Update()
        {
            if (!VAWorld.Initialized || !_world) return;

            if (IsDevSdkActive)
            {
                if (!_renderingStateKnown || _lastRenderingEnabled != showDebugWindow)
                {
                    _world.World.RenderingEnabled = showDebugWindow;
                    if (showDebugWindow) _world.World.FieldOfView = 90f * Mathf.Deg2Rad;

                    _lastRenderingEnabled = showDebugWindow;
                    _renderingStateKnown = true;
                }

                if (_listener)
                {
                    var position = _listener.position;
                    var pitch = -_listener.rotation.eulerAngles.x * Mathf.Deg2Rad;
                    var yaw = _listener.rotation.eulerAngles.y * Mathf.Deg2Rad;
                    if (!_cameraStateKnown || (position - _lastCameraPosition).sqrMagnitude > 0.000001f)
                    {
                        _world.World.CameraPosition = new Vector(position.x, position.y, position.z);
                        _lastCameraPosition = position;
                    }

                    if (!_cameraStateKnown || !Mathf.Approximately(pitch, _lastCameraPitch))
                    {
                        _world.World.CameraPitch = pitch;
                        _lastCameraPitch = pitch;
                    }

                    if (!_cameraStateKnown || !Mathf.Approximately(yaw, _lastCameraYaw))
                    {
                        _world.World.CameraYaw = yaw;
                        _lastCameraYaw = yaw;
                    }

                    _cameraStateKnown = true;
                }
            }
        }

        private void OnGUI()
        {
            if (!showDebugStats || !VAWorld.Initialized || !_world ||
                (!showWorldTimings && !showListenerReverb)) return;

            RefreshStats();

            var activeListener = VAListener.Instance;
            var hasReverb = activeListener && activeListener.HasEmitter;
            var panelRows = 0;
            if (showWorldTimings && _timingsExpanded) panelRows += 9;
            if (showListenerReverb && hasReverb && _reverbExpanded) panelRows += 7;
            var panelHeaders = 0;
            if (showWorldTimings) panelHeaders++;
            if (showListenerReverb && hasReverb) panelHeaders++;
            var panelHeight = panelRows * (RowHeight + 2f) + panelHeaders * 20f + 12f;
            var x = offset.x;
            if (corner is VADebuggerCorner.TopRight or VADebuggerCorner.BottomRight)
                x = Screen.width - PanelWidth - offset.x;
            var y = offset.y;
            if (corner is VADebuggerCorner.BottomLeft or VADebuggerCorner.BottomRight)
                y = Screen.height - panelHeight - offset.y;

            GUILayout.BeginArea(new Rect(x, y, PanelWidth, panelHeight), GUI.skin.box);
            if (showWorldTimings)
            {
                _timingsExpanded = GUILayout.Toggle(_timingsExpanded, "World timings", GUI.skin.button,
                    GUILayout.Height(18));
                if (_timingsExpanded)
                {
                    DrawValue("Main thread", _timingValues[0], "ms");
                    DrawValue("Preparation", _timingValues[1], "ms");
                    DrawValue("Raytracing", _timingValues[2], "ms");
                    DrawValue("Analysis", _timingValues[3], "ms");
                    DrawValue("Submit to wake", _timingValues[4], "ms");
                    DrawValue("Wake to fanout", _timingValues[5], "ms");
                    DrawValue("Fanout to last wake", _timingValues[6], "ms");
                    DrawValue("Last wake to work", _timingValues[7], "ms");
                    DrawValue("Completion work", _timingValues[8], "ms");
                }
            }

            if (showListenerReverb && hasReverb)
            {
                _reverbExpanded = GUILayout.Toggle(_reverbExpanded, "Listener reverb", GUI.skin.button,
                    GUILayout.Height(18));
                if (_reverbExpanded)
                {
                    DrawValue("Returned", _reverbValues[0], "%");
                    DrawValue("Outside", _reverbValues[1], "%");
                    DrawValue("Measured decay LF", _reverbValues[2], "s");
                    DrawValue("Measured decay HF", _reverbValues[3], "s");
                    DrawValue("Material roughness", _reverbValues[4], "");
                    DrawValue("Material absorption LF", _reverbValues[5], "");
                    DrawValue("Material absorption HF", _reverbValues[6], "");
                }
            }

            GUILayout.EndArea();
        }

        private void RefreshStats()
        {
            var w = _world ? _world.World : null;
            if (showWorldTimings && _timingsExpanded && w != null)
            {
                _timingValues[0] = SafeRead(() => w.MainThreadTime);
                _timingValues[1] = SafeRead(() => w.PreparationTime);
                _timingValues[2] = SafeRead(() => w.RaytracingTime);
                _timingValues[3] = SafeRead(() => w.AnalysisTime);
                _timingValues[4] = SafeRead(() => w.SubmitToWakeTime);
                _timingValues[5] = SafeRead(() => w.WakeToFanoutTime);
                _timingValues[6] = SafeRead(() => w.FanoutToLastWakeTime);
                _timingValues[7] = SafeRead(() => w.LastWakeToWorkTime);
                _timingValues[8] = SafeRead(() => w.CompletionWorkTime);
            }

            var listener = VAListener.Instance;
            if (showListenerReverb && _reverbExpanded)
            {
                _reverbValues[0] = SafeRead(() => ReadReverb(listener, r => r.ReturnedPercent));
                _reverbValues[1] = SafeRead(() => ReadReverb(listener, r => r.OutsidePercent));
                _reverbValues[2] = SafeRead(() => ReadReverb(listener, r => r.MeasuredDecayTimeLF));
                _reverbValues[3] = SafeRead(() => ReadReverb(listener, r => r.MeasuredDecayTimeHF));
                _reverbValues[4] = SafeRead(() => ReadReverb(listener, r => r.MaterialRoughness));
                _reverbValues[5] = SafeRead(() => ReadReverb(listener, r => r.MaterialAbsorptionLF));
                _reverbValues[6] = SafeRead(() => ReadReverb(listener, r => r.MaterialAbsorptionHF));
            }
        }

        private static double? SafeRead(Func<double?> readValue)
        {
            try
            {
                var value = readValue?.Invoke();
                if (!value.HasValue || double.IsNaN(value.Value) || double.IsInfinity(value.Value)) return null;
                return value;
            }
            catch
            {
                return null;
            }
        }

        private static void DrawValue(string label, double? value, string unit)
        {
            var valueText = "-";
            if (value.HasValue)
            {
                valueText = value.Value.ToString("0.####", CultureInfo.InvariantCulture);
                if (!string.IsNullOrEmpty(unit)) valueText += " " + unit;
            }

            GUILayout.Label($"{label}: {valueText}", GUILayout.Height(RowHeight));
        }

        private static double? ReadReverb(VAListener listener, Func<ProcessedReverb, float> readValue)
        {
            if (!listener || !listener.HasEmitter) return null;
            var reverb = listener.Emitter.ProcessedReverb;
            if (reverb == null || !IsValid(ref reverb)) return null;
            return readValue(reverb);
        }

        public void ExportWorld(string fileName = "WorldExport.va")
        {
            if (!IsDevSdkActive || !_world)
            {
                Debug.LogWarning(
                    $"{nameof(ExportWorld)}() requires {nameof(VAWorld)} to be initialized and the Dev SDK to be active.",
                    this);
                return;
            }

            if (string.IsNullOrWhiteSpace(fileName)) fileName = "WorldExport.va";
            _world.World.Export(fileName);
            var fullPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), fileName));
            VALogger.Log($"World exported to '{fullPath}'.");
        }

#if VAUDIO_C_SDK_IMPORTED
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsValid(ref ProcessedReverb reverb)
        {
            unsafe
            {
                return reverb.native != null;
            }
        }
#else
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsValid(ref ProcessedReverb reverb) => reverb != null;
#endif
    }

    public enum VADebuggerCorner
    {
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight
    }
}