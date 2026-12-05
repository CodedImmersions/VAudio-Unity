using UnityEngine;
using UnityEngine.UIElements;
using VAudioUnity.Editor.PluginManager.Core;

namespace VAudioUnity.Editor.PluginManager.GUI
{
    internal class SettingsTab : IVAudioManagerTab
    {
        public string TabName => "Settings";
        public Texture TabIcon => VAManagerStyles.SkinIcon("SettingsIcon@2x", "d_SettingsIcon@2x");

        public void Build(VisualElement container)
        {
            var settings = VAPluginSettings.instance;
            container.Add(VAManagerStyles.SectionHeader("Settings"));

            var card = VAManagerStyles.Card();
            card.Add(VAManagerStyles.SubHeader("General"));

            var verboseToggle = new Toggle("Editor Verbose Logging")
            {
                value = settings.VerboseLogging,
                tooltip = "Show editor-only diagnostic logs to help identify plugin setup issues."
            };
            verboseToggle.RegisterValueChangedCallback(evt => settings.VerboseLogging = evt.newValue);
            card.Add(verboseToggle);

            var tokenField = new TextField("GitHub PAT")
            {
                isPasswordField = true,
                tooltip =
                    "Used to increase GitHub API limits. Create a token at https://github.com/settings/personal-access-tokens."
            };
            tokenField.SetValueWithoutNotify(VASecureSettings.GitHubPersonalAccessToken);
            tokenField.RegisterValueChangedCallback(evt =>
                VASecureSettings.GitHubPersonalAccessToken = evt.newValue);
            card.Add(tokenField);
            container.Add(card);
        }
    }
}