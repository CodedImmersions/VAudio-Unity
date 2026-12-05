using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VAudioUnity.Editor.PluginManager.Core;
using PluginImporter = VAudioUnity.Editor.PluginManager.Core.PluginImporter;

namespace VAudioUnity.Editor.PluginManager.GUI
{
    internal class PluginsTab : IVAudioManagerTab
    {
        private const string DownloadURL = "https://vercidium.com/pricing";
        public const string PluginsFolderName = "Plugins";
        public const string NativeWrapperFolderName = "NativeWrapper";

        private readonly Dictionary<(AssemblyPlatform Platform, AssemblyArchitecture Architecture), PluginRow> _rows =
            new();

        private Button _deletePluginsButton;
        private Version _detectedSdkVersion;

        private VisualElement _dropBox;
        private Label _dropLabel;
        private Label _editorSdkDetail;
        private Label _editorSdkStatus;
        private bool _hasDuplicateAssemblies;
        private Button _importButton;
        private VisualElement _installedContainer;
        private VisualElement _matrixContainer;
        private Button _removeWrapperButton;

        private VAPluginSettings _settings;
        private Label _statusLabel;
        private bool _unsupportedSdkVersion;
        private Button _wrapperImportButton;

        private VisualElement _wrapperSection;
        private Label _wrapperStatusLabel;

        public string TabName => "Plugins";

        public Texture TabIcon => VAManagerStyles.SkinIcon("FolderOpened Icon", "FolderOpened On Icon");

        public void Build(VisualElement container)
        {
            _settings = VAPluginSettings.instance;

            container.Add(VAManagerStyles.SectionHeader("Plugins"));
            container.Add(new Label("Import the Vercidium Audio SDK assemblies and manage build variants.")
            {
                style = { color = VAManagerStyles.SubText, marginBottom = 14 }
            });

            if (_settings.SdkType == VASdkType.C) container.Add(BuildEditorSdkSection());

            container.Add(BuildDropZone());

            _matrixContainer = new VisualElement { style = { marginTop = 4 } };
            container.Add(_matrixContainer);

            container.Add(BuildImportSection());

            var installedHeader = VAManagerStyles.SubHeader("Installed Variants");
            installedHeader.style.marginTop = 24;
            container.Add(installedHeader);
            container.Add(
                new Label(
                        "Production variants are included in player builds. Dev variants stay disabled for builds and can be preloaded for this Editor only.")
                    { style = { color = VAManagerStyles.SubText, marginBottom = 8, whiteSpace = WhiteSpace.Normal } });
            _installedContainer = new VisualElement();
            container.Add(_installedContainer);

            _wrapperSection = new VisualElement();
            var header = VAManagerStyles.SubHeader("Native Wrapper");
            header.style.marginTop = 40;
            _wrapperSection.Add(header);

            _wrapperSection.Add(
                new Label("Downloads and builds the managed wrapper source matching your imported SDK's version.")
                    { style = { color = VAManagerStyles.SubText, marginBottom = 14 } });
            _wrapperSection.Add(BuildWrapperImportSection());
            container.Add(_wrapperSection);

            RenderMatrix();
            RenderInstalledVariants();
        }


        public void OnShow()
        {
            RenderMatrix();
            RenderInstalledVariants();
            UpdateEditorSdkStatus();
            _wrapperSection.style.display = _settings.SdkType == VASdkType.C ? DisplayStyle.Flex : DisplayStyle.None;
            UpdateWrapperImportButtonState();
            UpdateRemoveWrapperButtonState();
        }

        private VisualElement BuildDropZone()
        {
            var section = new VisualElement();
            var header = VAManagerStyles.SubHeader("ZIP Contents");
            header.style.marginTop = 24;
            section.Add(header);
            _dropBox = VAManagerStyles.Card();
            _dropBox.style.alignItems = Align.Center;
            _dropBox.style.paddingTop = 24;
            _dropBox.style.paddingBottom = 24;
            _dropBox.style.borderTopWidth = 1;
            _dropBox.style.borderBottomWidth = 1;
            _dropBox.style.borderLeftWidth = 1;
            _dropBox.style.borderRightWidth = 1;
            _dropBox.style.borderTopColor = VAManagerStyles.BorderColor;
            _dropBox.style.borderBottomColor = VAManagerStyles.BorderColor;
            _dropBox.style.borderLeftColor = VAManagerStyles.BorderColor;
            _dropBox.style.borderRightColor = VAManagerStyles.BorderColor;

            _dropLabel = new Label("Drag and drop the Vercidium Audio SDK .zip here!")
            {
                style = { color = VAManagerStyles.SubText }
            };
            _dropBox.Add(_dropLabel);

            var downloadButton = new Button(() => Application.OpenURL(DownloadURL))
            {
                text = "Download ZIP",
                style = { width = 100, height = 24, marginTop = 5 },
                tooltip = DownloadURL
            };

            var buttons = new VisualElement
                { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            buttons.Add(downloadButton);

            var browseButton = new Button(() =>
            {
                var path = EditorUtility.OpenFilePanel("Select VAudio SDK ZIP", string.Empty, "zip");
                if (!string.IsNullOrEmpty(path)) OnZipDropped(path);
            }) { text = "Browse...", style = { width = 100, height = 24, marginTop = 5, marginLeft = 6 } };

            buttons.Add(browseButton);
            _dropBox.Add(buttons);

            _dropBox.RegisterCallback<DragUpdatedEvent>(_ =>
            {
                var hasZip = DragAndDrop.paths != null && DragAndDrop.paths.Any(p =>
                    Path.GetExtension(p).Equals(".zip", StringComparison.OrdinalIgnoreCase));
                DragAndDrop.visualMode = hasZip ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
            });

            _dropBox.RegisterCallback<DragPerformEvent>(_ =>
            {
                DragAndDrop.AcceptDrag();
                var zipPath = DragAndDrop.paths?.FirstOrDefault(p =>
                    Path.GetExtension(p).Equals(".zip", StringComparison.OrdinalIgnoreCase));

                if (string.IsNullOrEmpty(zipPath))
                {
                    Debug.LogWarning("No .zip file found in the dropped items.");
                    return;
                }

                OnZipDropped(zipPath);
            });

            section.Add(_dropBox);
            return section;
        }

        private VisualElement BuildEditorSdkSection()
        {
            var section = new VisualElement();
            var card = VAManagerStyles.Card();
            card.Add(new Label("Current Editor SDK")
            {
                style =
                {
                    fontSize = 16,
                    unityFontStyleAndWeight = FontStyle.Bold,
                    color = VAManagerStyles.HeaderText,
                    marginBottom = 6
                }
            });
            _editorSdkStatus = new Label
            {
                style =
                {
                    fontSize = 13, unityFontStyleAndWeight = FontStyle.Bold, color = VAManagerStyles.HeaderText,
                    marginBottom = 4
                }
            };
            _editorSdkDetail = new Label
            {
                style = { fontSize = 11, color = VAManagerStyles.SubText, whiteSpace = WhiteSpace.Normal }
            };
            card.Add(_editorSdkStatus);
            card.Add(_editorSdkDetail);
            card.Add(
                new Label("Choose an imported binary from below. If you switch binaries, the editor will restart.")
                    { style = { color = VAManagerStyles.SubText, marginTop = 8, whiteSpace = WhiteSpace.Normal } });
            section.Add(card);
            return section;
        }

        private void UpdateEditorSdkStatus()
        {
            if (_editorSdkStatus == null) return;

            var selected = EditorSdkSelector.SelectedPath;
            if (string.IsNullOrEmpty(selected))
            {
                _editorSdkStatus.tooltip = null;
                _editorSdkStatus.text = "No SDK selected";
                UpdateUnselectedSdkDetail();
                return;
            }

            _editorSdkStatus.text = FormatVariantLabel(selected);
            UpdateSelectedSdkDetail(selected);
            _editorSdkStatus.tooltip = selected;
        }

        private void UpdateUnselectedSdkDetail()
        {
            var loadedPath = EditorSdkSelector.LoadedPath;
            if (string.IsNullOrEmpty(loadedPath))
            {
                _editorSdkDetail.text = "Import a compatible variant, then choose Use in Editor.";
                return;
            }

            _editorSdkDetail.text =
                $"{FormatVariantLabel(loadedPath)} remains loaded until the Editor restarts.";
        }

        private void UpdateSelectedSdkDetail(string selectedPath)
        {
            var loadedPath = EditorSdkSelector.LoadedPath;
            if (loadedPath == selectedPath)
            {
                _editorSdkDetail.text = "Loaded in this Editor session.";
                return;
            }

            if (string.IsNullOrEmpty(loadedPath))
            {
                _editorSdkDetail.text = "This selection will load after you restart the Editor.";
                return;
            }

            _editorSdkDetail.text = $"Restart to switch from {FormatVariantLabel(loadedPath)}.";
        }

        private static string FormatVariantLabel(string assetPath)
        {
            var parts = assetPath.Replace('\\', '/').Split('/');
            if (parts.Length < 4 || !Enum.TryParse(parts[^4], out AssemblyPlatform platform) ||
                !Enum.TryParse(parts[^3], out AssemblyArchitecture architecture) ||
                !Enum.TryParse(parts[^2], out AssemblyType type)) return Path.GetFileNameWithoutExtension(assetPath);

            var platformName = platform switch
            {
                AssemblyPlatform.Windows => "Windows",
                AssemblyPlatform.MacOS => "macOS",
                AssemblyPlatform.Linux => "Linux",
                _ => platform.ToString()
            };
            var architectureName = architecture switch
            {
                AssemblyArchitecture.X64 => "x64",
                AssemblyArchitecture.X86 => "x86",
                AssemblyArchitecture.ARM64 => "ARM64",
                AssemblyArchitecture.ARM32 => "ARM32",
                AssemblyArchitecture.AnyCPU => "Universal",
                _ => architecture.ToString()
            };
            var typeName = type switch
            {
                AssemblyType.Dev => "Dev",
                AssemblyType.Production => "Production",
                _ => type.ToString()
            };
            return $"{platformName} {architectureName} {typeName}";
        }

        private void RenderInstalledVariants()
        {
            if (_installedContainer == null) return;
            _installedContainer.Clear();

            var variants = InstalledPluginsManager.GetInstalledVariants();

            if (variants.Count == 0)
            {
                _installedContainer.Add(new Label("No SDKs installed yet.")
                    { style = { color = VAManagerStyles.SubText } });
                return;
            }

            var groupedVariants = variants.GroupBy(v => (v.info.Platform, v.info.Architecture))
                .OrderBy(g => g.Key.Platform).ThenBy(g => g.Key.Architecture).ToList();
            _installedContainer.Add(BuildInstalledTableHeader());
            for (var i = 0; i < groupedVariants.Count; i++)
            {
                var group = groupedVariants[i].ToList();
                var platform = groupedVariants[i].Key.Platform;
                var architecture = groupedVariants[i].Key.Architecture;
                var dev = group.FirstOrDefault(v => v.info.Type == AssemblyType.Dev);
                var prod = group.FirstOrDefault(v => v.info.Type == AssemblyType.Production);
                var hasDev = !string.IsNullOrEmpty(dev.folder);
                var hasProd = !string.IsNullOrEmpty(prod.folder);
                var hasDevSdk = !string.IsNullOrEmpty(dev.library);
                var hasProdSdk = !string.IsNullOrEmpty(prod.library);

                var row = new VisualElement
                {
                    style =
                    {
                        flexDirection = FlexDirection.Row,
                        alignItems = Align.Center,
                        minHeight = 34,
                        paddingLeft = 10,
                        paddingRight = 10,
                        paddingTop = 4,
                        paddingBottom = 4,
                        backgroundColor =
                            i % 2 == 0 ? VAManagerStyles.TableRowPrimary : VAManagerStyles.TableRowAlternate,
                        borderBottomWidth = 1,
                        borderBottomColor = VAManagerStyles.BorderColor
                    }
                };
                var details = new VisualElement { style = { flexGrow = 1 } };
                var title = platform == AssemblyPlatform.DotNet
                    ? $"C# {FormatArchitecture(architecture)}"
                    : $"{FormatPlatform(platform)} {FormatArchitecture(architecture)}";
                details.Add(new Label(title) { style = { unityFontStyleAndWeight = FontStyle.Bold } });
                var tags = new VisualElement
                {
                    style = { flexDirection = FlexDirection.Row, marginTop = 2 }
                };
                if (hasDev) tags.Add(BuildVariantTag("Dev"));
                if (hasProd) tags.Add(BuildVariantTag("Production"));
                if (hasDevSdk && !hasProdSdk)
                    tags.Add(new Label("Missing Production")
                        { style = { color = new Color(0.9f, 0.55f, 0.25f), fontSize = 10, marginLeft = 3 } });
                details.Add(tags);
                row.Add(details);

                var isNative = platform != AssemblyPlatform.DotNet;
                var loadedPath = GetMatchingSdkPath(isNative, EditorSdkSelector.LoadedPath, dev, prod);
                var selectedPath = GetMatchingSdkPath(isNative, EditorSdkSelector.SelectedPath, dev, prod);
                var editorVariant =
                    group.FirstOrDefault(v =>
                        EditorSdkSelector.IsCurrentEditorVariant(v.info) && !string.IsNullOrEmpty(v.library));
                var editorSupported = isNative && !string.IsNullOrEmpty(editorVariant.folder) &&
                                      (editorVariant.info.Type != AssemblyType.Dev || hasProdSdk);

                var actions = BuildInstalledRowActions();
                if (isNative)
                {
                    actions.Add(BuildActiveIndicator(!string.IsNullOrEmpty(loadedPath)));
                    var defaultPath = GetDefaultSdkPath(selectedPath, dev.library, prod.library);
                    var paired = hasDevSdk && hasProdSdk;
                    var unavailableReason = GetUnavailableSdkReason(hasDevSdk, hasProdSdk);
                    actions.Add(BuildSdkUseControl(defaultPath, selectedPath, dev, prod, paired, editorSupported,
                        unavailableReason));
                }

                actions.Add(BuildRemoveControl(group, hasDev, hasProd));
                row.Add(actions);
                _installedContainer.Add(row);
            }
        }

        private static string GetMatchingSdkPath(bool isNative, string currentPath,
            (VAudioAssembly info, string folder, string library) dev,
            (VAudioAssembly info, string folder, string library) prod)
        {
            if (!isNative) return null;
            if (currentPath == dev.library) return dev.library;
            return currentPath == prod.library ? prod.library : null;
        }

        private static string GetDefaultSdkPath(string selectedPath, string devPath, string productionPath)
        {
            if (!string.IsNullOrEmpty(selectedPath)) return selectedPath;
            return !string.IsNullOrEmpty(devPath) ? devPath : productionPath;
        }

        private static string GetUnavailableSdkReason(bool hasDevSdk, bool hasProductionSdk)
        {
            if (hasDevSdk && !hasProductionSdk)
                return "Dev SDK requires the matching Production SDK.";
            return "This variant does not match the current Editor platform and architecture.";
        }

        private static string FormatPlatform(AssemblyPlatform platform)
        {
            return platform switch
            {
                AssemblyPlatform.MacOS => "macOS",
                _ => platform.ToString()
            };
        }

        private static string FormatArchitecture(AssemblyArchitecture architecture)
        {
            return architecture switch
            {
                AssemblyArchitecture.X64 => "x64",
                AssemblyArchitecture.X86 => "x86",
                AssemblyArchitecture.ARM64 => "ARM64",
                AssemblyArchitecture.ARM32 => "ARM32",
                AssemblyArchitecture.AnyCPU => "Universal",
                _ => architecture.ToString()
            };
        }

        private static Label BuildVariantTag(string text)
        {
            return new Label(text)
            {
                style =
                {
                    fontSize = 10,
                    color = VAManagerStyles.SubText,
                    marginRight = 5,
                    paddingTop = 1,
                    paddingBottom = 1,
                    paddingLeft = 5,
                    paddingRight = 5,
                    backgroundColor = VAManagerStyles.VariantTagBackground,
                    borderTopWidth = 1,
                    borderBottomWidth = 1,
                    borderLeftWidth = 1,
                    borderRightWidth = 1,
                    borderTopColor = VAManagerStyles.VariantTagBorder,
                    borderBottomColor = VAManagerStyles.VariantTagBorder,
                    borderLeftColor = VAManagerStyles.VariantTagBorder,
                    borderRightColor = VAManagerStyles.VariantTagBorder,
                    borderTopLeftRadius = 3,
                    borderTopRightRadius = 3,
                    borderBottomLeftRadius = 3,
                    borderBottomRightRadius = 3
                }
            };
        }

        private static VisualElement BuildActiveIndicator(bool active)
        {
            var indicator = new VisualElement
            {
                tooltip = active ? "Loaded in this Editor session." : "Not loaded in this Editor session.",
                style =
                {
                    width = 8,
                    height = 8,
                    marginLeft = 3,
                    marginRight = 7,
                    borderTopLeftRadius = 4,
                    borderTopRightRadius = 4,
                    borderBottomLeftRadius = 4,
                    borderBottomRightRadius = 4,
                    backgroundColor = active ? new Color(0.25f, 0.78f, 0.38f) : Color.clear
                }
            };
            return indicator;
        }

        private VisualElement BuildSdkUseControl(string defaultPath, string selectedPath,
            (VAudioAssembly info, string folder, string library) dev,
            (VAudioAssembly info, string folder, string library) prod,
            bool paired, bool editorSupported, string unavailableReason)
        {
            var control = new VisualElement
            {
                style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginRight = 4 }
            };
            var selectedIsLoaded = !string.IsNullOrEmpty(selectedPath) &&
                                   EditorSdkSelector.LoadedPath == selectedPath;
            var playTooltip = unavailableReason;
            if (editorSupported) playTooltip = "Use the selected SDK in this Editor after restart.";

            var playButton = CreateIconButton("d_PlayButton@2x", "Use",
                () => SelectEditorSdk(defaultPath), playTooltip,
                editorSupported && (selectedPath != defaultPath || !selectedIsLoaded));
            if (paired)
            {
                playButton.style.marginRight = 0;
                playButton.style.borderTopRightRadius = 0;
                playButton.style.borderBottomRightRadius = 0;
            }

            control.Add(playButton);
            if (!paired) return control;

            var menuButton = CreateIconButton("d_dropdown", "v", () =>
            {
                if (!editorSupported) return;
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent("Dev SDK"), selectedPath == dev.library,
                    () => SelectEditorSdk(dev.library));
                menu.AddItem(new GUIContent("Production SDK"), selectedPath == prod.library,
                    () => SelectEditorSdk(prod.library));
                menu.ShowAsContext();
            }, editorSupported ? "Choose Dev or Production for this Editor." : unavailableReason, editorSupported);
            menuButton.style.width = 20;
            menuButton.style.marginLeft = 0;
            menuButton.style.borderTopLeftRadius = 0;
            menuButton.style.borderBottomLeftRadius = 0;
            menuButton.style.borderLeftWidth = 1;
            menuButton.style.borderLeftColor = VAManagerStyles.BorderColor;
            control.Add(menuButton);
            return control;
        }

        private void SelectEditorSdk(string assetPath)
        {
            EditorSdkSelector.Select(assetPath);
            UpdateEditorSdkStatus();
            RenderInstalledVariants();
        }

        private VisualElement BuildRemoveControl(List<(VAudioAssembly info, string folder, string library)> variants,
            bool hasDev, bool hasProd)
        {
            var tooltip = "Remove this installed SDK variant.";
            if (hasDev && hasProd)
                tooltip = "Choose which SDK variant to remove. Production stays installed while Dev is present.";
            return CreateIconButton("TreeEditor.Trash", "-", Remove, tooltip, true);


            void Remove()
            {
                if (hasDev && hasProd)
                {
                    var menu = new GenericMenu();
                    var dev = variants.First(v => v.info.Type == AssemblyType.Dev);
                    menu.AddItem(new GUIContent("Remove Dev"), false, () => RemoveVariant(dev.folder));
                    menu.AddDisabledItem(new GUIContent("Remove Production (remove Dev first)"));
                    menu.ShowAsContext();
                    return;
                }

                var variant = variants[0];
                RemoveVariant(variant.folder);
            }
        }

        private static VisualElement BuildInstalledTableHeader()
        {
            var row = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    minHeight = 28,
                    paddingLeft = 10,
                    paddingRight = 10,
                    backgroundColor = VAManagerStyles.TableRowAlternate,
                    borderBottomWidth = 1,
                    borderBottomColor = VAManagerStyles.BorderColor
                }
            };
            row.Add(new Label("SDK Variant")
            {
                style = { flexGrow = 1, unityFontStyleAndWeight = FontStyle.Bold, color = VAManagerStyles.SubText }
            });
            row.Add(new Label("Actions")
            {
                style =
                {
                    width = 120, unityTextAlign = TextAnchor.MiddleCenter, unityFontStyleAndWeight = FontStyle.Bold,
                    color = VAManagerStyles.SubText
                }
            });
            return row;
        }

        private static VisualElement BuildInstalledRowActions()
        {
            return new VisualElement
            {
                style =
                {
                    width = 120,
                    flexDirection = FlexDirection.Row,
                    justifyContent = Justify.FlexEnd,
                    alignItems = Align.Center
                }
            };
        }

        private static Button CreateIconButton(string iconName, string fallbackText, Action onClick, string tooltip,
            bool enabled)
        {
            var button = new Button(onClick)
            {
                tooltip = tooltip,
                style =
                {
                    width = 28,
                    height = 24,
                    marginLeft = 2,
                    marginRight = 2,
                    paddingLeft = 0,
                    paddingRight = 0,
                    paddingTop = 0,
                    paddingBottom = 0,
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    justifyContent = Justify.Center
                }
            };

            if (EditorGUIUtility.IconContent(iconName)?.image is { } icon)
                button.Add(new Image
                {
                    image = icon,
                    scaleMode = ScaleMode.ScaleToFit,
                    style = { width = 14, height = 14, flexGrow = 0, flexShrink = 0, alignSelf = Align.Center }
                });
            else button.text = fallbackText;

            button.SetEnabled(enabled);
            return button;
        }

        private void RemoveVariant(string assetFolder)
        {
            if (!EditorUtility.DisplayDialog("Remove SDK Variant", $"Remove {assetFolder}?", "Remove", "Cancel"))
                return;
            PluginRemover.RemoveVariant(assetFolder);
            AssetDatabase.Refresh();
            RenderInstalledVariants();
            UpdateEditorSdkStatus();
        }

        private void OnZipDropped(string zipPath)
        {
            _dropLabel.text = $"Loaded: {Path.GetFileName(zipPath)}";

            var preview = PluginImporter.PreviewSDKZip(zipPath);
            _detectedSdkVersion = preview.SdkVersion;
            _unsupportedSdkVersion = !preview.IsSupported;
            UpdateWrapperImportButtonState();

            _rows.Clear();
            _hasDuplicateAssemblies = false;

            if (_unsupportedSdkVersion)
            {
                _dropLabel.text = $"Unsupported ZIP: {Path.GetFileName(zipPath)}";
                _statusLabel.text = _detectedSdkVersion == null
                    ? "This ZIP has no readable SDK version. Import stopped."
                    : $"VAudio v{_detectedSdkVersion} is unsupported. This manager supports the {VAWrapperDownloader.SupportedSdkMinorVersion}.x minor release. Import stopped.";
                RenderMatrix();
                return;
            }

            if (preview.DuplicateVariant is { } duplicate)
            {
                _hasDuplicateAssemblies = true;
                var duplicatePaths = string.Join("\n", preview.DuplicatePaths);
                _statusLabel.text =
                    $"Duplicate SDK assemblies found ({duplicate.Platform} {duplicate.Architecture} {duplicate.Type}). Import stopped.";
                Debug.LogError(
                    $"The SDK .zip contains multiple assemblies for {duplicate.Platform} {duplicate.Architecture} {duplicate.Type}. Import stopped:\n{duplicatePaths}");
                RenderMatrix();
                return;
            }

            foreach (var info in preview.Assemblies)
            {
                var key = (info.Platform, info.Architecture);
                if (!_rows.TryGetValue(key, out var row))
                {
                    row = new PluginRow();
                    _rows[key] = row;
                }

                if (info.Type == AssemblyType.Dev) row.Dev = info;
                else row.Prod = info;
            }

            RenderMatrix();
        }

        private void RenderMatrix()
        {
            _matrixContainer.Clear();

            if (_hasDuplicateAssemblies)
            {
                _matrixContainer.Add(
                    new Label(
                        "Import failed due to duplicate assemblies of the same type. Please wait for a fix from the plugin maintainer.")
                    {
                        style = { color = VAManagerStyles.SubText, marginTop = 10, whiteSpace = WhiteSpace.Normal }
                    });
                UpdateImportButtonState();
                return;
            }

            if (_rows.Count == 0)
            {
                _matrixContainer.Add(new Label("Load an SDK ZIP to see its variants.")
                    { style = { color = VAManagerStyles.SubText, marginTop = 10 } });
                UpdateImportButtonState();
                return;
            }

            foreach (var (key, row) in _rows)
            {
                if (IsSelectedSdkBackend(key.Platform) && IsSelectedTargetPlatform(key.Platform)) continue;
                if (row.DevToggle != null) row.DevToggle.value = false;
                if (row.ProdToggle != null) row.ProdToggle.value = false;
                row.DevToggle = null;
                row.ProdToggle = null;
            }

            if (_settings.SdkType == VASdkType.Unset)
            {
                _matrixContainer.Add(new Label("Select an SDK backend in the Welcome tab to see variants.")
                    { style = { color = VAManagerStyles.SubText, marginTop = 10 } });
                UpdateImportButtonState();
                return;
            }

            var rows = _rows
                .Where(kvp => IsSelectedSdkBackend(kvp.Key.Platform) && IsSelectedTargetPlatform(kvp.Key.Platform))
                .OrderBy(kvp => kvp.Key.Platform)
                .ThenBy(kvp => kvp.Key.Architecture)
                .ToList();

            if (rows.Count == 0)
            {
                if (_settings.SdkType == VASdkType.C && !_rows.Keys.Any(key =>
                        IsSelectedSdkBackend(key.Platform) && IsSelectedTargetPlatform(key.Platform)))
                {
                    _matrixContainer.Add(
                        new Label("The ZIP has no variants for the platforms selected in the Welcome tab.")
                            { style = { color = VAManagerStyles.SubText, marginTop = 10 } });
                    UpdateImportButtonState();
                    return;
                }

                var backendName = _settings.SdkType == VASdkType.C ? "C" : "C#";
                _matrixContainer.Add(new Label($"This ZIP contains no {backendName} SDK variants.")
                    { style = { color = VAManagerStyles.SubText, marginTop = 10 } });
                UpdateImportButtonState();
                return;
            }

            _matrixContainer.Add(BuildMatrixHeaderRow());

            for (var i = 0; i < rows.Count; i++)
            {
                var (key, row) = rows[i];
                _matrixContainer.Add(BuildMatrixRow(key.Platform, key.Architecture, row, i));
            }

            UpdateImportButtonState();
        }

        private bool IsSelectedSdkBackend(AssemblyPlatform platform)
        {
            if (_settings.SdkType == VASdkType.Unset) return false;
            if (_settings.SdkType == VASdkType.C) return platform != AssemblyPlatform.DotNet;
            return platform == AssemblyPlatform.DotNet;
        }

        private bool IsSelectedTargetPlatform(AssemblyPlatform platform)
        {
            if (_settings.SdkType != VASdkType.C) return true;
            var flag = platform switch
            {
                AssemblyPlatform.Windows => VATargetPlatforms.Windows,
                AssemblyPlatform.MacOS => VATargetPlatforms.MacOS,
                AssemblyPlatform.Linux => VATargetPlatforms.Linux,
                AssemblyPlatform.Android => VATargetPlatforms.Android,
                _ => VATargetPlatforms.None
            };
            return flag != VATargetPlatforms.None && (_settings.TargetPlatforms & flag) != 0;
        }

        private void SetAllVisibleSelections(bool selected)
        {
            foreach (var (key, row) in _rows)
            {
                if (!IsSelectedSdkBackend(key.Platform) || !IsSelectedTargetPlatform(key.Platform)) continue;
                if (row.Prod.HasValue && row.ProdToggle != null) row.ProdToggle.value = selected;
                if (row.Dev.HasValue && row.Prod.HasValue && row.DevToggle != null)
                    row.DevToggle.value = selected;
            }

            UpdateImportButtonState();
        }

        #region Helper Methods

        private static void CenterToggle(Toggle toggle, bool isDev)
        {
            toggle.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                var input = toggle.Q(className: Toggle.inputUssClassName);
                if (input == null) return;

                input.style.flexDirection = new StyleEnum<FlexDirection>(FlexDirection.Column);
                if (isDev)
                {
                    input.style.marginLeft = 15;
                    input.style.marginRight = 3;
                }
                else
                {
                    input.style.marginLeft = StyleKeyword.None;
                    input.style.marginRight = StyleKeyword.None;
                }
            });
        }

        #endregion

        private class PluginRow
        {
            public VAudioAssembly? Dev;
            public Toggle DevToggle;
            public VAudioAssembly? Prod;
            public Toggle ProdToggle;
        }

        #region Builders

        private VisualElement BuildMatrixHeaderRow()
        {
            var row = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    minHeight = 28,
                    paddingLeft = 10,
                    paddingRight = 10,
                    backgroundColor = VAManagerStyles.TableRowAlternate,
                    borderBottomWidth = 1,
                    borderBottomColor = VAManagerStyles.BorderColor
                }
            };
            var platformHeader = new VisualElement
            {
                style = { flexGrow = 1, flexDirection = FlexDirection.Row, alignItems = Align.Center }
            };
            platformHeader.Add(new Label("Platform")
            {
                style =
                {
                    flexGrow = 1, unityFontStyleAndWeight = FontStyle.Bold, color = VAManagerStyles.SubText,
                    fontSize = 11
                }
            });
            platformHeader.Add(new Button(() => SetAllVisibleSelections(true))
            {
                text = "Select All", tooltip = "Select every available variant.",
                style = { height = 22, marginLeft = 6 }
            });
            platformHeader.Add(new Button(() => SetAllVisibleSelections(false))
            {
                text = "Select None", tooltip = "Clear every variant selection.",
                style = { height = 22, marginLeft = 4 }
            });
            row.Add(platformHeader);
            row.Add(new Label("Dev")
            {
                style =
                {
                    width = 60, unityTextAlign = TextAnchor.MiddleCenter, unityFontStyleAndWeight = FontStyle.Bold,
                    color = VAManagerStyles.SubText, fontSize = 11
                }
            });
            row.Add(new Label("Prod")
            {
                style =
                {
                    width = 60, unityTextAlign = TextAnchor.MiddleCenter, unityFontStyleAndWeight = FontStyle.Bold,
                    color = VAManagerStyles.SubText, fontSize = 11
                }
            });

            return row;
        }

        private VisualElement BuildMatrixRow(AssemblyPlatform platform, AssemblyArchitecture architecture,
            PluginRow row, int index)
        {
            var rowElement = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    alignItems = Align.Center,
                    minHeight = 34,
                    paddingLeft = 10,
                    paddingRight = 10,
                    paddingTop = 4,
                    paddingBottom = 4,
                    backgroundColor = index % 2 == 0
                        ? VAManagerStyles.TableRowPrimary
                        : VAManagerStyles.TableRowAlternate,
                    borderBottomWidth = 1,
                    borderBottomColor = VAManagerStyles.BorderColor
                }
            };

            var labelText = platform == AssemblyPlatform.DotNet
                ? $"C# - {architecture}"
                : $"C - {platform} {architecture}";
            var label = new Label(labelText) { style = { flexGrow = 1 } };
            rowElement.Add(label);

            row.DevToggle = new Toggle
            {
                value = false, style = { width = 60, minWidth = 60, unityTextAlign = TextAnchor.MiddleCenter },
                tooltip = "Import Dev for this platform and architecture. Prod is also required for player builds."
            };
            row.DevToggle.SetEnabled(row.Dev.HasValue && row.Prod.HasValue);
            CenterToggle(row.DevToggle, true);
            rowElement.Add(row.DevToggle);

            row.ProdToggle = new Toggle
            {
                value = row.Prod.HasValue,
                style = { width = 60, minWidth = 60, unityTextAlign = TextAnchor.MiddleCenter },
                tooltip = "Import the Production SDK for this platform and architecture. Required for player builds."
            };
            row.ProdToggle.SetEnabled(row.Prod.HasValue);
            row.DevToggle.RegisterValueChangedCallback(evt =>
            {
                if (evt.newValue && row.Prod.HasValue && !row.ProdToggle.value) row.ProdToggle.value = true;
                UpdateImportButtonState();
            });
            row.ProdToggle.RegisterValueChangedCallback(evt =>
            {
                if (!evt.newValue && row.DevToggle.value) row.DevToggle.value = false;
                UpdateImportButtonState();
            });

            CenterToggle(row.ProdToggle, false);
            rowElement.Add(row.ProdToggle);

            return rowElement;
        }

        #endregion

        #region Importer

        private VisualElement BuildImportSection()
        {
            var row = new VisualElement
                { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 12 } };

            _importButton = new Button(OnImportClicked)
            {
                text = "Import Selected",
                tooltip = "Adds or updates the selected SDK variants. Remove unneeded variants below.",
                style = { height = 30, width = 150 }
            };
            row.Add(_importButton);

            _deletePluginsButton = new Button(DeleteImportedPlugins)
            {
                text = "Remove Imported Plugins",
                style = { height = 30, marginLeft = 6 }
            };
            row.Add(_deletePluginsButton);

            _statusLabel = new Label { style = { marginLeft = 10, color = VAManagerStyles.SubText } };
            row.Add(_statusLabel);

            UpdateDeleteButtonState();

            return row;
        }

        private void UpdateImportButtonState()
        {
            if (_importButton == null) return;
            if (_unsupportedSdkVersion)
            {
                _importButton.SetEnabled(false);
                return;
            }

            if (_hasDuplicateAssemblies)
            {
                _importButton.SetEnabled(false);
                return;
            }

            var anySelected = _rows.Values.Any(r =>
                (r.DevToggle?.value == true && r.Dev.HasValue) || (r.ProdToggle?.value == true && r.Prod.HasValue));

            _importButton.SetEnabled(anySelected);
            if (_statusLabel == null || anySelected) return;
            _statusLabel.text = string.Empty;
            if (_settings.SdkType != VASdkType.Unset &&
                _rows.Keys.Any(key => IsSelectedSdkBackend(key.Platform)))
                _statusLabel.text = "Select at least one assembly to import.";
        }

        private void OnImportClicked()
        {
            if (_hasDuplicateAssemblies || _unsupportedSdkVersion) return;

            var selectedAssemblies = new List<VAudioAssembly>();
            foreach (var row in _rows.Values)
            {
                if (row.DevToggle?.value == true && row.Dev is { } dev)
                    selectedAssemblies.Add(dev);
                if (row.ProdToggle?.value == true && row.Prod is { } prod)
                    selectedAssemblies.Add(prod);
            }

            var importedFiles = PluginImporter.ImportAssemblies(selectedAssemblies, _settings.GameType,
                _settings.SdkType);
            _statusLabel.text = $"Imported {importedFiles.Count} file(s).";
            UpdateDeleteButtonState();
            RenderInstalledVariants();
        }

        private void UpdateDeleteButtonState()
        {
            _deletePluginsButton?.SetEnabled(InstalledPluginsManager.HasImportedPlugins());
        }

        private void DeleteImportedPlugins()
        {
            if (!EditorUtility.DisplayDialog("Remove VAudio Plugins",
                    "This removes ALL imported VA binaries. The Native Wrapper source will remain installed if you're using the C SDK. Are you sure you want to continue?",
                    "Remove Plugins", "Cancel")) return;

            var result = PluginRemover.RemoveImportedPlugins();
            if (result.RestartRequired)
            {
                if (!EditorUtility.DisplayDialog("Editor Restart",
                        "Some SDK files are still loaded. The Editor must restart to finish removing them. Restart now?",
                        "Restart", "Cancel"))
                {
                    _statusLabel.text =
                        "Removal is incomplete; restart was not scheduled. You can retry removal when ready.";
                    UpdateDeleteButtonState();
                    RenderInstalledVariants();
                    UpdateEditorSdkStatus();
                    return;
                }

                PluginRemover.ScheduleImportedPluginsRemoval(result.ContainsCSharpSdk);
                _statusLabel.text = "Removal will finish after the Editor restarts.";
                return;
            }

            _statusLabel.text =
                $"Removed {result.FilesRemoved} imported plugin file(s) across {result.VariantsRemoved} variant(s).";
            UpdateDeleteButtonState();
            RenderInstalledVariants();
            UpdateEditorSdkStatus();
        }

        #endregion

        #region Native Wrapper Importer

        private void UpdateWrapperImportButtonState()
        {
            if (_wrapperImportButton == null) return;

            var gameTypeSelected = _settings.GameType != VAGameType.Unset;
            var sdkDropped = _detectedSdkVersion != null;
            var sdkSupported = sdkDropped && VAWrapperDownloader.IsSdkVersionSupported(_detectedSdkVersion);

            _wrapperImportButton.SetEnabled(gameTypeSelected && sdkSupported);

            if (!sdkDropped)
            {
                _wrapperImportButton.tooltip = gameTypeSelected
                    ? "Drop the SDK zip above first."
                    : "Select a 2D or 3D game type in Settings and drop the SDK zip above first.";
                return;
            }

            if (!sdkSupported)
            {
                _wrapperImportButton.tooltip =
                    $"Native wrapper branches are available for the {VAWrapperDownloader.SupportedSdkMinorVersion}.x SDK series.";
                return;
            }

            _wrapperImportButton.tooltip = gameTypeSelected
                ? "Downloads and imports the native wrapper matching your imported SDK version."
                : "Select a 2D or 3D game type in Settings first.";
        }

        private void UpdateRemoveWrapperButtonState()
        {
            if (_removeWrapperButton == null) return;

            var wrapperImported = InstalledPluginsManager.IsNativeWrapperInstalled();
            _removeWrapperButton.SetEnabled(wrapperImported);
            _removeWrapperButton.tooltip = wrapperImported
                ? "Remove the native wrapper."
                : "No native wrapper is currently installed.";
        }

        private VisualElement BuildWrapperImportSection()
        {
            var section = new VisualElement();
            var row = new VisualElement
                { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginTop = 12 } };

            _wrapperImportButton = new Button(OnWrapperImportClicked)
                { text = "Import Native Wrapper", style = { height = 30, width = 150 } };
            row.Add(_wrapperImportButton);

            _removeWrapperButton = new Button(RemoveNativeWrapper)
                { text = "Remove Native Wrapper", style = { height = 30, marginLeft = 6 } };
            row.Add(_removeWrapperButton);

            _wrapperStatusLabel = new Label { style = { color = VAManagerStyles.SubText, marginTop = 4 } };
            row.Add(_wrapperStatusLabel);

            UpdateWrapperImportButtonState();
            UpdateRemoveWrapperButtonState();

            section.Add(row);
            return section;
        }

        private void RemoveNativeWrapper()
        {
            if (!EditorUtility.DisplayDialog("Remove Native Wrapper",
                    "This removes the entire NativeWrapper folder. Are you sure you want to continue?",
                    "Remove Wrapper", "Cancel")) return;

            try
            {
                PluginRemover.RemoveNativeWrapper();
            }
            catch (DirectoryNotFoundException)
            {
                _wrapperStatusLabel.text = "Native wrapper folder was not found.";
                return;
            }

            AssetDatabase.Refresh();
            _wrapperStatusLabel.text = "Native wrapper removed.";
            UpdateRemoveWrapperButtonState();
        }

        private async void OnWrapperImportClicked()
        {
            if (_detectedSdkVersion == null)
            {
                _wrapperStatusLabel.text = "No SDK version detected yet. drop the SDK zip first.";
                return;
            }

            if (!VAWrapperDownloader.IsSdkVersionSupported(_detectedSdkVersion))
            {
                _wrapperStatusLabel.text =
                    $"Native wrapper branches are available for the {VAWrapperDownloader.SupportedSdkMinorVersion}.x SDK series.";
                return;
            }

            _wrapperImportButton.SetEnabled(false);
            try
            {
                _wrapperStatusLabel.text = "Preparing wrapper destination...";
                var variantFolderName = await PluginImporter.ImportNativeWrapperAsync(_detectedSdkVersion,
                    _settings.GameType, _settings.SdkType, status => _wrapperStatusLabel.text = status);
                _wrapperStatusLabel.text =
                    $"Native wrapper imported for VAudio v{_detectedSdkVersion} ({variantFolderName}).";
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                _wrapperStatusLabel.text = $"Wrapper import failed! Reason: {exception.Message}";
            }
            finally
            {
                UpdateWrapperImportButtonState();
                UpdateRemoveWrapperButtonState();
            }
        }

        #endregion
    }
}