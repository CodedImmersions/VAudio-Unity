using UnityEngine;
using UnityEngine.UIElements;

namespace VAudioUnity.Editor.PluginManager.GUI
{
    internal class SupportTab : IVAudioManagerTab
    {
        private const string WebsiteUrl = "https://vercidium.com";
        private const string VaDocsUrl = "https://vercidium.com/docs";
        private const string VaUnityDocsUrl = "https://docs.codedimmersions.com/vaudio-unity/";
        private const string IssueUrl = "https://github.com/CodedImmersions/VAudio-Unity/issues";


        public string TabName => "Support";
        public Texture TabIcon => VAManagerStyles.SkinIcon("_Help@2x", "d__Help@2x");

        public void Build(VisualElement container)
        {
            container.Add(VAManagerStyles.SectionHeader("Support"));
            container.Add(new Label("Resources and links.")
            {
                style = { color = VAManagerStyles.SubText, marginBottom = 14 }
            });

            var card = VAManagerStyles.Card();
            card.Add(BuildLinkRow("VA Website", "The main website for Vercidium Audio.", WebsiteUrl, true, false));
            card.Add(BuildLinkRow("VA SDK Docs", "Read about the main SDK.", VaDocsUrl, false, false));
            card.Add(BuildLinkRow("VA Unity Docs", "Read about the Unity plugin.", VaUnityDocsUrl, false, false));
            card.Add(BuildLinkRow("Report an Issue", "Report bugs and see existing issues.", IssueUrl, false, true));
            container.Add(card);
        }

        private static VisualElement BuildLinkRow(string title, string description, string url, bool isTop,
            bool isBottom)
        {
            var row = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    justifyContent = Justify.SpaceBetween,
                    height = 44
                }
            };

            if (!isTop)
            {
                row.style.borderTopWidth = 1;
                row.style.borderTopColor = VAManagerStyles.BorderColor;
            }

            if (!isBottom)
            {
                row.style.borderBottomWidth = 1;
                row.style.borderBottomColor = VAManagerStyles.BorderColor;
            }

            var textColumn = new VisualElement { style = { flexGrow = 1 } };
            textColumn.Add(new Label(title) { style = { unityFontStyleAndWeight = FontStyle.Bold } });
            textColumn.Add(new Label(description)
            {
                style = { color = VAManagerStyles.SubText, fontSize = 11 }
            });
            row.Add(textColumn);
            row.Add(new Button(() => Application.OpenURL(url))
            {
                text = "Open",
                tooltip = url,
                style = { width = 70, height = 24 }
            });
            return row;
        }
    }
}