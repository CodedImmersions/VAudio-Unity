using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VAudioUnity.Editor.PluginManager.GUI
{
    internal static class VAManagerStyles
    {
        public const int NavWidth = 190;
        public const int NavButtonHeight = 36;

        private static Color SelectionColor =>
            EditorGUIUtility.GetBuiltinSkin(EditorSkin.Inspector).settings.selectionColor;

        public static Color NavBackground => WithAlpha(Color.black, 0.12f);
        public static Color ContentBackground => Color.clear;
        public static Color NavButtonIdle => WithAlpha(Color.black, 0.1f);
        public static Color NavButtonHover => WithAlpha(Color.white, 0.06f);
        public static Color NavButtonSelected => WithAlpha(SelectionColor, 0.32f);
        public static StyleColor HeaderText => StyleKeyword.Null;
        public static StyleColor SubText => StyleKeyword.Null;

        public static Color BorderColor => WithAlpha(
            EditorGUIUtility.isProSkin ? Color.white : Color.black, 0.18f);

        public static Color TableRowPrimary => Color.clear;
        public static Color TableRowAlternate => WithAlpha(Color.white, 0.045f);
        public static Color VariantTagBackground => WithAlpha(SelectionColor, 0.08f);
        public static Color VariantTagBorder => WithAlpha(SelectionColor, 0.22f);

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        public static Texture SkinIcon(string lightSkinName, string darkSkinName)
        {
            return EditorGUIUtility.IconContent(EditorGUIUtility.isProSkin ? darkSkinName : lightSkinName).image;
        }


        public static Label SectionHeader(string text)
        {
            var label = new Label(text)
            {
                style =
                {
                    fontSize = 20,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    color = HeaderText,
                    marginBottom = 12
                }
            };
            return label;
        }

        public static Label SubHeader(string text)
        {
            var label = new Label(text)
            {
                style =
                {
                    fontSize = 13,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    color = HeaderText,
                    marginBottom = 6
                }
            };
            return label;
        }

        public static VisualElement Card()
        {
            var card = new VisualElement();
            card.AddToClassList(HelpBox.ussClassName);
            card.style.flexDirection = FlexDirection.Column;
            card.style.alignItems = Align.Stretch;
            card.style.paddingLeft = 12;
            card.style.paddingRight = 12;
            card.style.paddingTop = 10;
            card.style.paddingBottom = 10;
            card.style.marginBottom = 8;
            return card;
        }
    }

    internal interface IVAudioManagerTab
    {
        string TabName { get; }
        Texture TabIcon { get; }

        void Build(VisualElement container);

        void OnShow()
        {
        }

        void OnHide()
        {
        }
    }
}