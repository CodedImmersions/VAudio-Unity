using System;
using UnityEditor;
using UnityEngine;

namespace VAudioUnity.Editor.PluginManager.Core
{
    public enum VAGameType
    {
        Unset,
        TwoD,
        ThreeD
    }

    public enum VASdkType
    {
        Unset,
        C,
        CSharp
    }

    public enum VAAudioMiddlewareType
    {
        Unset = 0,
        Unity = 1,
        FMOD = 2,
        Wwise = 3
    }

    [Flags]
    public enum VATargetPlatforms
    {
        None = 0,
        Windows = 1 << 0,
        MacOS = 1 << 1,
        Linux = 1 << 2,
        Android = 1 << 3
    }

    [FilePath("ProjectSettings/VAPluginSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    public class VAPluginSettings : ScriptableSingleton<VAPluginSettings>
    {
        [SerializeField] private VAGameType gameType = VAGameType.Unset;
        [SerializeField] private VASdkType sdkType = VASdkType.Unset;
        [SerializeField] private VAAudioMiddlewareType middlewareType = VAAudioMiddlewareType.Unset;
        [SerializeField] private VATargetPlatforms targetPlatforms = VATargetPlatforms.None;
        [SerializeField] private bool verboseLogging;

        public VAGameType GameType
        {
            get => gameType;
            set => SetDirty(ref gameType, value);
        }

        public VASdkType SdkType
        {
            get => sdkType;
            set => SetDirty(ref sdkType, value);
        }

        public VAAudioMiddlewareType AudioMiddlewareType
        {
            get => middlewareType;
            set => SetDirty(ref middlewareType, value);
        }

        public VATargetPlatforms TargetPlatforms
        {
            get => targetPlatforms;
            set => SetDirty(ref targetPlatforms, value);
        }

        public bool VerboseLogging
        {
            get => verboseLogging;
            set => SetDirty(ref verboseLogging, value);
        }

        public bool IsGameTypeSet => gameType != VAGameType.Unset;
        public bool IsSdkTypeSet => sdkType != VASdkType.Unset;
        public bool IsAudioMiddlewareSet => middlewareType != VAAudioMiddlewareType.Unset;

        public bool RequiresPlatformStep => sdkType == VASdkType.C;
        public bool IsPlatformStepSatisfied => !RequiresPlatformStep || targetPlatforms != VATargetPlatforms.None;

        public bool IsWizardComplete =>
            IsGameTypeSet && IsSdkTypeSet && IsAudioMiddlewareSet && IsPlatformStepSatisfied;

        private void SetDirty<T>(ref T field, T value)
        {
            if (Equals(field, value)) return;
            field = value;
            SaveAsText();
        }

        public void SaveAsText()
        {
            Save(true);
        }
    }

    internal static class VASecureSettings
    {
        private static string PatKey => $"VA.GitHubPAT.{PlayerSettings.productGUID}";

        public static string GitHubPersonalAccessToken
        {
            get => EditorPrefs.GetString(PatKey, string.Empty);
            set => EditorPrefs.SetString(PatKey, value);
        }

        public static bool HasPersonalAccessToken => !string.IsNullOrEmpty(GitHubPersonalAccessToken);

        public static void ClearToken()
        {
            EditorPrefs.DeleteKey(PatKey);
        }
    }
}