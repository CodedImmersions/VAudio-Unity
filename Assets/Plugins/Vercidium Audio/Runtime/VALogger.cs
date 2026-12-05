using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace VAudioUnity
{
#if UNITY_6000_5_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class VALogger
    {
        private const string EditorLogLevel = "VALogLevel";

#if UNITY_EDITOR
        private static LogLevel _currentLogLevel = LoadEditorLogLevel();
#else
        private static LogLevel _currentLogLevel = LogLevel.Info;
#endif

        public static LogLevel CurrentLogLevel
        {
            get => _currentLogLevel;
            set
            {
                _currentLogLevel = IsValid(value) ? value : LogLevel.Info;
#if UNITY_EDITOR
                EditorPrefs.SetInt(EditorLogLevel, (int)_currentLogLevel);
#endif
            }
        }

#if UNITY_EDITOR
        private static LogLevel LoadEditorLogLevel()
        {
            var savedValue = EditorPrefs.GetInt(EditorLogLevel, (int)LogLevel.Info);
            var level = (LogLevel)savedValue;
            return IsValid(level) ? level : LogLevel.Info;
        }
#endif

        private static bool IsValid(LogLevel level)
        {
            return level <= LogLevel.None;
        }

        private static bool IsEnabled(LogLevel messageLevel)
        {
            return _currentLogLevel != LogLevel.None && messageLevel >= _currentLogLevel;
        }

        internal static void Log(string log, Object context = null)
        {
            Write(LogLevel.Info, log, context);
        }

        internal static void LogWarning(string log, Object context = null)
        {
            Write(LogLevel.Warning, log, context);
        }

        internal static void LogError(string log, Object context = null)
        {
            Write(LogLevel.Error, log, context);
        }

        internal static void LogInternal(string log)
        {
            WriteInternal(LogLevel.Info, log);
        }

        internal static void LogWarningInternal(string log)
        {
            WriteInternal(LogLevel.Warning, log);
        }

        internal static void LogErrorInternal(string log)
        {
            WriteInternal(LogLevel.Error, log);
        }

        private static void Write(LogLevel level, string log, Object context)
        {
            if (!IsEnabled(level)) return;

            switch (level)
            {
                case LogLevel.Info:
#if UNITY_EDITOR
                    Debug.Log($"<color=#85FFA4>[VAudio]</color> {log}", context);
#else
                    Debug.Log($"[VAudio] {log}", context);
#endif
                    break;
                case LogLevel.Warning:
#if UNITY_EDITOR
                    Debug.LogWarning($"<color=#85FFA4>[VAudio]</color> {log}", context);
#else
                    Debug.LogWarning($"[VAudio] {log}", context);
#endif
                    break;
                default:
#if UNITY_EDITOR
                    Debug.LogError($"<color=#85FFA4>[VAudio]</color> {log}", context);
#else
                    Debug.LogError($"[VAudio] {log}", context);
#endif
                    break;
            }
        }

        private static void WriteInternal(LogLevel level, string log)
        {
            if (!IsEnabled(level)) return;

            switch (level)
            {
                case LogLevel.Info:
#if UNITY_EDITOR
                    Debug.Log($"<color=#5BAB6F>[VAudio Internal]</color> {log}");
#else
                    Debug.Log($"[VAudio Internal] {log}");
#endif
                    break;
                case LogLevel.Warning:
#if UNITY_EDITOR
                    Debug.LogWarning($"<color=#5BAB6F>[VAudio Internal]</color> {log}");
#else
                    Debug.LogWarning($"[VAudio Internal] {log}");
#endif
                    break;
                default:
#if UNITY_EDITOR
                    Debug.LogError($"<color=#5BAB6F>[VAudio Internal]</color> {log}");
#else
                    Debug.LogError($"[VAudio Internal] {log}");
#endif
                    break;
            }
        }
    }

    public enum LogLevel : byte
    {
        Info = 0,
        Warning = 1,
        Error = 2,
        Fatal = 3, //reserved for fatal errors/exceptions, not used at this time
        None = 4
    }
}