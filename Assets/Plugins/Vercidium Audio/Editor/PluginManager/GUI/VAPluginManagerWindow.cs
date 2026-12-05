using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using PluginImporter = VAudioUnity.Editor.PluginManager.Core.PluginImporter;

namespace VAudioUnity.Editor.PluginManager.GUI
{
    public class VAPluginManagerWindow : EditorWindow
    {
        private readonly Dictionary<IVAudioManagerTab, Button> _navButtons = new();

        private readonly Dictionary<IVAudioManagerTab, VisualElement> _tabRoots = new();

        private readonly List<IVAudioManagerTab> _tabs = new()
        {
            new WelcomeTab(),
            new PluginsTab(),
            new SettingsTab(),
            new SupportTab()
        };

        private IVAudioManagerTab _activeTab;
        private ScrollView _contentPane;

        public void CreateGUI()
        {
            rootVisualElement.style.flexDirection = FlexDirection.Row;
            rootVisualElement.Add(BuildNav());
            rootVisualElement.Add(BuildContentPane());

            SelectTab(_tabs[0]);
        }

        [InitializeOnLoadMethod]
        private static void OpenWindowIfNoPluginPresent()
        {
            EditorApplication.delayCall += () =>
            {
                PluginImporter.NormalizeExistingEditorCompatibility();
                var assets = AssetDatabase.FindAssets($"l:{PluginImporter.PluginLabel}");
                if (assets == null || assets.Length == 0) Open();
            };
        }

        [MenuItem("Window/Vercidium Audio/Plugin Manager")]
        public static void Open()
        {
            PluginImporter.NormalizeExistingEditorCompatibility();
            var window = GetWindow<VAPluginManagerWindow>();
            window.titleContent = new GUIContent("VA Plugin Manager", Resources.Load<Texture2D>("VA_Logo"));
            window.minSize = new Vector2(760, 480);
            window.Show();
        }

        private VisualElement BuildNav()
        {
            var nav = new VisualElement
            {
                style =
                {
                    width = VAManagerStyles.NavWidth,
                    minWidth = VAManagerStyles.NavWidth,
                    backgroundColor = VAManagerStyles.NavBackground,
                    paddingTop = 8,
                    borderRightWidth = 1,
                    borderRightColor = VAManagerStyles.BorderColor
                }
            };

            var logo = new Image
            {
                image = Resources.Load<Texture2D>("VA_Logo_Horizontal"),
                scaleMode = ScaleMode.ScaleToFit,
                style =
                {
                    width = VAManagerStyles.NavWidth,
                    height = 32,
                    marginTop = 5,
                    marginBottom = 12
                }
            };

            nav.Add(logo);
            var navItems = new VisualElement
            {
                style =
                {
                    flexGrow = 1
                }
            };
            foreach (var tab in _tabs) navItems.Add(BuildNavButton(tab));
            nav.Add(navItems);

            return nav;
        }

        private Button BuildNavButton(IVAudioManagerTab tab)
        {
            var button = new Button(() => SelectTab(tab))
            {
                style =
                {
                    height = VAManagerStyles.NavButtonHeight,
                    marginLeft = 6,
                    marginRight = 6,
                    marginTop = 2,
                    marginBottom = 2,

                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,

                    backgroundColor = VAManagerStyles.NavButtonIdle,

                    borderTopWidth = 0,
                    borderBottomWidth = 0,
                    borderLeftWidth = 0,
                    borderRightWidth = 0,

                    borderTopLeftRadius = 4,
                    borderTopRightRadius = 4,
                    borderBottomLeftRadius = 4,
                    borderBottomRightRadius = 4,

                    paddingLeft = 12,
                    paddingRight = 10
                },
                text = ""
            };

            var label = new Label(tab.TabName)
            {
                style =
                {
                    flexGrow = 1,
                    unityTextAlign = TextAnchor.MiddleLeft
                }
            };

            var icon = new Image
            {
                image = tab.TabIcon,
                scaleMode = ScaleMode.ScaleToFit,
                style =
                {
                    width = 24,
                    height = 24,
                    marginLeft = 8
                }
            };

            button.Add(label);
            button.Add(icon);

            button.RegisterCallback<MouseEnterEvent>(_ =>
            {
                if (_activeTab != tab) button.style.backgroundColor = VAManagerStyles.NavButtonHover;
            });
            button.RegisterCallback<MouseLeaveEvent>(_ =>
            {
                if (_activeTab != tab) button.style.backgroundColor = VAManagerStyles.NavButtonIdle;
            });

            _navButtons[tab] = button;
            return button;
        }

        private ScrollView BuildContentPane()
        {
            _contentPane = new ScrollView(ScrollViewMode.Vertical)
            {
                style =
                {
                    flexGrow = 1,
                    backgroundColor = VAManagerStyles.ContentBackground
                }
            };
            _contentPane.contentContainer.style.paddingLeft = 20;
            _contentPane.contentContainer.style.paddingRight = 20;
            _contentPane.contentContainer.style.paddingTop = 16;
            _contentPane.contentContainer.style.paddingBottom = 16;

            return _contentPane;
        }

        private void SelectTab(IVAudioManagerTab tab)
        {
            if (_activeTab == tab) return;

            if (_activeTab != null)
            {
                _activeTab.OnHide();
                _tabRoots[_activeTab].style.display = DisplayStyle.None;
                _navButtons[_activeTab].style.backgroundColor = VAManagerStyles.NavButtonIdle;
            }

            if (!_tabRoots.TryGetValue(tab, out var tabRoot))
            {
                tabRoot = new VisualElement { style = { flexGrow = 1 } };
                tab.Build(tabRoot);
                _tabRoots[tab] = tabRoot;
                _contentPane.Add(tabRoot);
            }

            tabRoot.style.display = DisplayStyle.Flex;
            _navButtons[tab].style.backgroundColor = VAManagerStyles.NavButtonSelected;

            _activeTab = tab;
            tab.OnShow();
        }
    }
}