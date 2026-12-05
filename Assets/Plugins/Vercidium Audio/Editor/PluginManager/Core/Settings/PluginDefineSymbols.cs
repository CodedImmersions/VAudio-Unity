using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;

namespace VAudioUnity.Editor.PluginManager.Core
{
    internal static class PluginDefineSymbols
    {
        private const string MainDefineSymbol = "VAUDIO_PLUGIN_IMPORTED";
        private const string TwoDimensionalDefineSymbol = "VAUDIO_2D_IMPORTED";
        private const string ThreeDimensionalDefineSymbol = "VAUDIO_3D_IMPORTED";
        private const string CSdkDefineSymbol = "VAUDIO_C_SDK_IMPORTED";
        private const string CSharpSdkDefineSymbol = "VAUDIO_CSHARP_SDK_IMPORTED";

        private static readonly BuildTargetGroup[] TargetGroups =
        {
            BuildTargetGroup.Standalone, BuildTargetGroup.Android, BuildTargetGroup.iOS,
            BuildTargetGroup.WebGL, BuildTargetGroup.PS4, BuildTargetGroup.PS5,
            BuildTargetGroup.XboxOne, BuildTargetGroup.WSA, BuildTargetGroup.tvOS,
            BuildTargetGroup.Switch
        };

        internal static void AddDefineSymbol(VAGameType gameType, VASdkType sdkType)
        {
            SetSymbolForAllGroups(true, gameType, sdkType);
        }

        internal static void RemoveDefineSymbol()
        {
            SetSymbolForAllGroups(false);
        }

        private static void SetSymbolForAllGroups(bool add, VAGameType gameType = VAGameType.Unset,
            VASdkType sdkType = VASdkType.Unset)
        {
            foreach (var group in TargetGroups)
            {
                if (!IsGroupSupported(group)) continue;
                var target = NamedBuildTarget.FromBuildTargetGroup(group);
                var symbols = new List<string>(PlayerSettings.GetScriptingDefineSymbols(target)
                    .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
                if (add)
                {
                    if (!symbols.Contains(MainDefineSymbol)) symbols.Add(MainDefineSymbol);

                    switch (gameType)
                    {
                        case VAGameType.TwoD:
                            if (!symbols.Contains(TwoDimensionalDefineSymbol)) symbols.Add(TwoDimensionalDefineSymbol);
                            break;
                        case VAGameType.ThreeD:
                            if (!symbols.Contains(ThreeDimensionalDefineSymbol))
                                symbols.Add(ThreeDimensionalDefineSymbol);
                            break;
                        case VAGameType.Unset:
                            break;
                        default:
                            throw new ArgumentOutOfRangeException(nameof(gameType), gameType, null);
                    }

                    switch (sdkType)
                    {
                        case VASdkType.C:
                            if (!symbols.Contains(CSdkDefineSymbol)) symbols.Add(CSdkDefineSymbol);
                            break;
                        case VASdkType.CSharp:
                            if (!symbols.Contains(CSharpSdkDefineSymbol)) symbols.Add(CSharpSdkDefineSymbol);
                            break;
                        case VASdkType.Unset:
                            break;
                        default:
                            throw new ArgumentOutOfRangeException(nameof(sdkType), sdkType, null);
                    }
                }
                else
                {
                    symbols.Remove(MainDefineSymbol);
                    symbols.Remove(TwoDimensionalDefineSymbol);
                    symbols.Remove(ThreeDimensionalDefineSymbol);
                    symbols.Remove(CSdkDefineSymbol);
                    symbols.Remove(CSharpSdkDefineSymbol);
                }

                PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", symbols));
            }
        }

        private static bool IsGroupSupported(BuildTargetGroup group)
        {
            try
            {
                PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.FromBuildTargetGroup(group));
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}