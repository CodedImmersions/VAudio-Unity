using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VAudioUnity.Editor.PluginManager.Core;

namespace VAudioUnity.Editor.PluginManager.GUI
{
    internal class WelcomeTab : IVAudioManagerTab
    {
        private Button _applyButton;
        private Label _applyStatusLabel;
        private Button _deleteFromProjectButton;

        private VAPluginSettings _settings;

        private VisualElement _step1Container;
        private VisualElement _step2Container;
        private VisualElement _step3Container;
        private VisualElement _step4Container;
        public string TabName => "Welcome";
        public Texture TabIcon => VAManagerStyles.SkinIcon("Import@2x", "d_Import@2x");

        public void Build(VisualElement container)
        {
            _settings = VAPluginSettings.instance;

            container.Add(VAManagerStyles.SectionHeader("Welcome"));
            container.Add(
                new Label(
                    "Welcome to the Vercidium Audio Plugin Manager!\nUse this window to set up the SDK to your liking.")
                {
                    style = { color = VAManagerStyles.SubText, marginBottom = 14 }
                });

            container.Add(BuildStep1());
            container.Add(BuildStep2());
            container.Add(BuildStep3());
            container.Add(BuildStep4());
            container.Add(BuildApplySection());

            RefreshStepStates();
        }

        private VisualElement BuildStep1()
        {
            var card = VAManagerStyles.Card();
            card.Add(BuildStepHeader("Step 1", "What type of game are you making?"));

            var row = BuildSegmentedRow();

            var twoDButton = BuildSegmentButton("2D", () => _settings.GameType == VAGameType.TwoD,
                () => SetGameType(VAGameType.TwoD), true, false);
            twoDButton.SetEnabled(false);
            twoDButton.tooltip = "2D support hasn't been implemented yet.";
            row.Add(twoDButton);

            row.Add(BuildSegmentButton("3D", () => _settings.GameType == VAGameType.ThreeD,
                () => SetGameType(VAGameType.ThreeD), false, true));

            card.Add(row);
            _step1Container = card;
            return card;
        }

        private void SetGameType(VAGameType type)
        {
            _settings.GameType = type;
            RefreshStepStates();
        }

        private VisualElement BuildStep2()
        {
            var card = VAManagerStyles.Card();
            card.Add(BuildStepHeader("Step 2", "Which SDK do you want to use?"));

            var row = BuildSegmentedRow();

            row.Add(BuildSegmentButton("C SDK", () => _settings.SdkType == VASdkType.C,
                () => SetSdkType(VASdkType.C), true, false));
            var csharpButton = BuildSegmentButton("C# SDK", () => _settings.SdkType == VASdkType.CSharp,
                () => SetSdkType(VASdkType.CSharp), false, true);

#if !NET8_0_OR_GREATER
            csharpButton.SetEnabled(false);
            csharpButton.tooltip = "Requires an Editor targeting .NET 8 or newer.";
#endif

            row.Add(csharpButton);
            card.Add(row);
            _step2Container = card;

            return card;
        }

        private void SetSdkType(VASdkType type)
        {
            _settings.SdkType = type;
            if (type != VASdkType.C) _settings.TargetPlatforms = VATargetPlatforms.None;

            RefreshStepStates();
        }

        private VisualElement BuildStep3()
        {
            var card = VAManagerStyles.Card();
            card.Add(BuildStepHeader("Step 3", "What's your current Audio Middleware?"));

            var row = BuildSegmentedRow();

            row.Add(BuildSegmentButton("Unity", () => _settings.AudioMiddlewareType == VAAudioMiddlewareType.Unity,
                () => SetAudioMiddleware(VAAudioMiddlewareType.Unity), true, false));
            var fmodButton = BuildSegmentButton("FMOD",
                () => _settings.AudioMiddlewareType == VAAudioMiddlewareType.FMOD,
                () => SetAudioMiddleware(VAAudioMiddlewareType.FMOD), false, false);
            var wwiseButton = BuildSegmentButton("Wwise",
                () => _settings.AudioMiddlewareType == VAAudioMiddlewareType.Wwise,
                () => SetAudioMiddleware(VAAudioMiddlewareType.Wwise), false, true);

            var projectAssetPaths = AssetDatabase.GetAllAssetPaths();

            if (!HasAssemblyDefinition(projectAssetPaths, "FMODUnity.asmdef"))
            {
                fmodButton.SetEnabled(false);
                fmodButton.tooltip = "FMOD is not currently supported.";
                // fmodButton.tooltip = "FMOD was not found in this project.";
            }

            if (!HasAssemblyDefinition(projectAssetPaths, "AK.Wwise.Unity.API.asmdef"))
            {
                wwiseButton.SetEnabled(false);
                wwiseButton.tooltip = "Wwise is not currently supported.";
                // wwiseButton.tooltip = "Wwise was not found in this project.";
            }

            row.Add(fmodButton);
            row.Add(wwiseButton);

            card.Add(row);
            _step3Container = card;

            return card;
        }

        private void SetAudioMiddleware(VAAudioMiddlewareType type)
        {
            _settings.AudioMiddlewareType = type;

            RefreshStepStates();
        }

        private VisualElement BuildStep4()
        {
            var card = VAManagerStyles.Card();
            card.Add(BuildStepHeader("Step 4", "Which platforms are you deploying to?"));

            var column = new VisualElement { style = { flexDirection = FlexDirection.Column, marginTop = 6 } };

            column.Add(BuildPlatformToggle("Windows", VATargetPlatforms.Windows));
            column.Add(BuildPlatformToggle("macOS", VATargetPlatforms.MacOS));
            column.Add(BuildPlatformToggle("Linux", VATargetPlatforms.Linux));
            column.Add(BuildPlatformToggle("Android", VATargetPlatforms.Android));

            card.Add(column);

            var hint = new Label("Only applies to the C SDK.")
            {
                style = { color = VAManagerStyles.SubText, fontSize = 11, marginTop = 6 }
            };
            card.Add(hint);

            _step4Container = card;
            return card;
        }

        private Toggle BuildPlatformToggle(string label, VATargetPlatforms flag)
        {
            var toggle = new Toggle(label)
            {
                value = (_settings.TargetPlatforms & flag) != 0,
                style = { marginBottom = 6 }
            };

            toggle.RegisterValueChangedCallback(evt =>
            {
                _settings.TargetPlatforms =
                    evt.newValue ? _settings.TargetPlatforms | flag : _settings.TargetPlatforms & ~flag;
                RefreshStepStates();
            });

            return toggle;
        }


        #region Application

        private VisualElement BuildApplySection()
        {
            var row = new VisualElement
                { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 12 } };

            _applyButton = new Button(OnApplyClicked)
            {
                text = "Apply Configuration",
                style = { height = 30, width = 140 }
            };
            row.Add(_applyButton);

            _deleteFromProjectButton = new Button(OnDeleteFromProjectClicked)
            {
                text = "Remove from Project",
                style = { height = 30, width = 140, marginLeft = 5 }
            };
#if !VAUDIO_PLUGIN_IMPORTED
            _deleteFromProjectButton.SetEnabled(false);
            _deleteFromProjectButton.tooltip = "VAudio is not imported.";
#endif
            row.Add(_deleteFromProjectButton);

            _applyStatusLabel = new Label { style = { marginLeft = 10, color = VAManagerStyles.SubText } };
            row.Add(_applyStatusLabel);

            return row;
        }

        private void OnApplyClicked()
        {
            _settings.SaveAsText();
            AssetDatabase.Refresh();

            _applyStatusLabel.text = "Applied!\nPlugins will be re-configured on your next SDK import." +
                                     "\nTo import the SDK, go to the Plugins tab.";
        }

        private void OnDeleteFromProjectClicked()
        {
#if VAUDIO_PLUGIN_IMPORTED
            if (!EditorUtility.DisplayDialog("Delete Vercidium Audio",
                    "This fully deletes VAudio and the Unity wrapper from your project. The Editor must restart to finish deletion. Continue?",
                    "Yes, do it!", "No, Cancel")) return;

            EditorApplication.LockReloadAssemblies();
            try
            {
                PluginRemover.SchedulePackageRemoval();
            }
            finally
            {
                AssetDatabase.Refresh();

                EditorApplication.UnlockReloadAssemblies();
            }
#endif
        }

        #endregion

        #region Helpers

        private static VisualElement BuildStepHeader(string stepLabel, string question)
        {
            var header = new VisualElement
                { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };

            header.Add(new Label(stepLabel) { style = { unityFontStyleAndWeight = FontStyle.Bold, marginRight = 12 } });
            header.Add(new Label(question) { style = { color = VAManagerStyles.HeaderText } });

            return header;
        }

        private static VisualElement BuildSegmentedRow()
        {
            return new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    marginTop = 6
                }
            };
        }

        private Button BuildSegmentButton(string label, Func<bool> isSelected, Action onClick, bool isFirst,
            bool isLast)
        {
            var button = new Button(() =>
            {
                onClick();
                RefreshStepStates();
            })
            {
                text = label,
                style =
                {
                    height = 40,
                    minWidth = 100,
                    whiteSpace = WhiteSpace.Normal,
                    marginLeft = 0,
                    marginRight = isLast ? 0 : -1,
                    borderTopLeftRadius = isFirst ? 3 : 0,
                    borderBottomLeftRadius = isFirst ? 3 : 0,
                    borderTopRightRadius = isLast ? 3 : 0,
                    borderBottomRightRadius = isLast ? 3 : 0
                },
                userData = isSelected
            };

            return button;
        }

        private void RefreshStepStates()
        {
            _step2Container.SetEnabled(_settings.IsGameTypeSet);

            var step3Relevant = _settings.IsSdkTypeSet;
            _step3Container.SetEnabled(step3Relevant);
            _step3Container.style.opacity = step3Relevant ? 1f : 0.5f;

            var showStep4 = _settings.SdkType == VASdkType.C;
            _step4Container.style.display = showStep4 ? DisplayStyle.Flex : DisplayStyle.None;

            RetintChoiceButtons(_step1Container);
            RetintChoiceButtons(_step2Container);
            RetintChoiceButtons(_step3Container);

            _applyButton.SetEnabled(_settings.IsWizardComplete);
            if (!_settings.IsWizardComplete) _applyStatusLabel.text = "Complete all required steps to apply.";
        }

        //TODO: uncomment when adding FMOD/Wwise support
        private static bool HasAssemblyDefinition(string[] assetPaths, string assemblyDefinitionFileName)
        {
            return false;
            // return assetPaths.Any(assetPath =>
            //     string.Equals(Path.GetFileName(assetPath), assemblyDefinitionFileName,
            //         StringComparison.OrdinalIgnoreCase));
        }

        private static void RetintChoiceButtons(VisualElement root)
        {
            root?.Query<Button>().ForEach(button =>
            {
                if (button.userData is not Func<bool> isSelected) return;
                button.style.backgroundColor = isSelected() ? VAManagerStyles.NavButtonSelected : StyleKeyword.Null;
            });
        }

        #endregion
    }
}