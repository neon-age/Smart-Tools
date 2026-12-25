
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Hierarchy;
using Unity.Hierarchy.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Toolbars;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Neonage.SmartTools
{
    [InitializeOnLoad]
    [NoAutoStaticsCleanup]
    internal static class SmartHierarchyUI
    {
        internal const int DefaultIndentStep = 14; // match HierarchyViewItem.k_IndentWidth
        
        internal const bool IsUnity7 = 
        #if UNITY_7000_0_OR_NEWER
        true;
        #else
        false;
        #endif

        internal class HierarchyViewData
        {
            public SmartToolsPrefs.Hierarchy prefs;
            public HierarchyWindow window;
            public VisualElement root;
            public Toolbar toolbar;
            public R.HierarchyView.Wrapper hierarchyView;
            public R.CollectionView.Wrapper collectionView;
            public VisualElement nameColumn;
            public VisualElement columnsHeader;
            public VisualElement columnsHeaderContainer;
            public List<(Column, VisualElement)> columns = new();
            public List<SmartHierarchyModule> modules = new();
            
            public bool IsDefaultIndentStep => IndentStep == DefaultIndentStep;
            public float DefaultIndentStep => SmartHierarchyUI.DefaultIndentStep;
            public float BaseIndentOffset => DefaultIndentStep - IndentStep;
            public float IndentStep01 => IndentStep / DefaultIndentStep;
            public float BaseIndent { get; set; }
            public float IndentStep { get; set; }

            public bool markForRebuild;
            public bool hasActiveColumn;
            public int layerColumnIndex;

            public void RebuildIfNeeded()
            {
                if (markForRebuild)
                {
                    markForRebuild = false;
                    collectionView.RefreshItems();
                    foreach (var module in modules)
                        module.OnForcedRepaint();
                    window.Repaint();
                }
            }
        }

        internal static Dictionary<HierarchyView, HierarchyViewData> RegisteredViews = new();
        static StyleSheet CustomStyleSheet;

        static int EditorTick;
        static int LastBindTick;
        static SmartToolsPrefs.Hierarchy Prefs;

        static SmartHierarchyUI()
        {
            RegisteredViews.Clear();
            EditorApplication.update += OnEditorUpdate;
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
            HierarchyWindow.BindViewItem += OnBindViewItem;
            HierarchyWindow.UnbindViewItem += OnUnbindViewItem;
            HierarchyWindow.UnbindView += OnUnbindView;
            CustomStyleSheet = Resources.Load<StyleSheet>("StyleSheets/SmartHierarchyUI");
        }

        static void OnEditorUpdate() 
        { 
            EditorTick++;
            foreach (var view in RegisteredViews.Values)
            {
                foreach (var module in view.modules)
                    module.OnEditorUpdate();
            }
        }
        static void OnHierarchyChanged()
        {
            foreach (var view in RegisteredViews.Values)
            {
                foreach (var module in view.modules)
                    module.OnHierarchyChanged();
            }
        }

        public static void ForceRepaintAll()
        {
            foreach (var (window, windowData) in RegisteredViews)
            {
                windowData.markForRebuild = true;
                //window.Repaint();
            }
        }

        static void OnUnbindView(HierarchyWindow window, HierarchyView hierarchyView)
        {
            if (RegisteredViews.TryGetValue(hierarchyView, out var view))
            {
                RegisteredViews.Remove(hierarchyView);
                foreach (var module in view.modules)
                    module.OnUnbindView();
            }
        }

        static void OnUnbindViewItem(HierarchyWindow window, HierarchyView hierarchyView, HierarchyViewItem item)
        {
            if (!RegisteredViews.TryGetValue(hierarchyView, out var view))
                return;
            foreach (var module in view.modules)
                module.OnUnbindViewItem(item);
        }
        static void OnBindViewItem(HierarchyWindow window, HierarchyView hierarchyView, HierarchyViewItem item)
        {
            Prefs = SmartToolsPrefs.Instance.hierarchy;

            if (!RegisteredViews.TryGetValue(hierarchyView, out var view))
            {
                var collectionView = hierarchyView.Q(className: "unity-collection-view");
                var columnsHeader = collectionView.Q("unity-multi-column-view__header-container");

                view = new()
                {
                    prefs = Prefs,
                    window = window,
                    root = hierarchyView.parent,
                    toolbar = hierarchyView.parent.Q<Toolbar>(className: "hierarchy-toolbar"),
                    hierarchyView = R.HierarchyView.Wrap(hierarchyView),
                    collectionView = R.CollectionView.Wrap(collectionView),
                    columnsHeader = columnsHeader,
                    columnsHeaderContainer = columnsHeader.Q(className: "unity-multi-column-header__scrollable-columns-container"),
                };
                RegisteredViews.Add(hierarchyView, view);
                
                if (CustomStyleSheet != null)
                    view.root.styleSheets.Add(CustomStyleSheet);

                view.root.schedule.Execute(view.RebuildIfNeeded).Every(50);
                AddShowColumnsToggle(view.toolbar);
                //AddSettingsButton(viewData.toolbar);

                view.modules.Add(new HierarchyNestingBranches(view));
                view.modules.Add(new HierarchyCustomIndentStep(view));

                foreach (var module in view.modules)
                    module.OnBindView();
            }

            var notDisabledItemContainer = item.parent; // parent of HierarchyViewItem is not marked with .unity-disabled when object is disabled
            var nameCell = notDisabledItemContainer.parent;
            var cellsContainer = nameCell.parent;
            var leftContainer = item.LeftCustomContainer.parent;
            var itemContainer = leftContainer.parent;
            var cellContainer = itemContainer.parent.parent.parent;
            var foldoutToggle = leftContainer.Q(className: "unity-foldout__toggle");

            view.nameColumn = view.columnsHeaderContainer.Q(name:"HierarchyViewColumn Name");
            
            if (LastBindTick != EditorTick)
            {
                LastBindTick = EditorTick;

                var useCompactToolbar = !IsUnity7;
                view.toolbar.EnableInClassList("compact-toolbar", useCompactToolbar);
                view.columnsHeader.EnableInClassList("hide-columns", Prefs.hideColumnsHeader);
            
                var columns = view.columnsHeaderContainer.Children().ToList();
                view.columns.Clear();
                view.hasActiveColumn = false;
                view.layerColumnIndex = -1;

                var columnIndex = 0;
                foreach (var column in view.hierarchyView.ListViewLayoutConfiguration.columns)
                {
                    if (!column.visible)
                        continue;
                    var name = column.name;
                    if (name != "Name")
                    {
                        if (Prefs.unlockColumnsMinWidth)
                            column.minWidth = 16;
                    }
                    if (name == "GameObject/Active")
                    {
                        view.hasActiveColumn = true;
                        //column.title = null;
                        //column.icon = EditorGUIUtility.IconContent("d_Toggle Icon").image as Texture2D;
                    }
                    if (name == "GameObject/Layer")
                    {
                        view.layerColumnIndex = columnIndex;
                        //column.title = null;
                        //column.icon = EditorGUIUtility.IconContent("d_SceneLayersToggle").image as Texture2D;
                    }
                    if (columnIndex < columns.Count)
                        view.columns.Add((column, columns[columnIndex]));
                    columnIndex++;
                }
            }

            var itemHeight = Prefs.itemHeight;
            if (view.collectionView.fixedItemHeight != itemHeight)
                view.collectionView.fixedItemHeight = itemHeight;

            var isCompactBaseIndent = Prefs.baseIndent == SmartToolsPrefs.Hierarchy.BaseIndent.Compact;
            leftContainer.style.marginLeft = isCompactBaseIndent ? -2 : 0;
            if (foldoutToggle != null)
                foldoutToggle.style.marginRight = isCompactBaseIndent ? 0 : 2;

            var setActiveToggle = notDisabledItemContainer.Q<SetActiveToggle>();

            if (setActiveToggle != null)
                setActiveToggle.style.display = DisplayStyle.None; 

            var leftTranslate = leftContainer.style.translate.value;
            leftTranslate.x = (int)(view.BaseIndentOffset + leftTranslate.x.value / DefaultIndentStep * Prefs.horizontalSpacing);
            leftContainer.style.translate = leftTranslate;
            leftContainer.style.marginRight = Prefs.allowNameOverflow ? -300 : leftTranslate.x;
                
            var nameOverflow = Prefs.allowNameOverflow ? Overflow.Visible : Overflow.Hidden;
            leftContainer.style.overflow = nameOverflow;
            itemContainer.style.overflow = nameOverflow;
            cellContainer.style.overflow = nameOverflow;
            
            if (TryGetGameObject(item, out var go)) 
            {
                if (Prefs.inlineActiveToggle)
                {
                    setActiveToggle ??= new SetActiveToggle() { style = { position = Position.Absolute, left = 0 }};
                    setActiveToggle.style.marginTop = IsUnity7 ? 0 : 1;
                    notDisabledItemContainer.Add(setActiveToggle);

                    setActiveToggle.Bind(go);
                    setActiveToggle.style.display = view.hasActiveColumn ? DisplayStyle.None : DisplayStyle.Flex;
                }
            }

            view.BaseIndent = (isCompactBaseIndent ? 10f : 12f) + view.BaseIndentOffset;
            view.IndentStep = Prefs.horizontalSpacing;

            foreach (var module in view.modules)
                module.OnBindViewItem(item);
        }

        public static bool TryGetGameObject(HierarchyViewItem item, out GameObject go)
        {
            if (item.Handler is HierarchyGameObjectHandler handler)
                return go = handler.GetGameObject(item.Node);
            go = null;
            return false;
        }

        //static void AddSettingsButton(Toolbar toolbar)
        //{
        //    var button = new ToolbarButton { iconImage = (Texture2D)EditorGUIUtility.IconContent("EditorSettings Icon").image };
        //    button.clicked += () => SettingsService.OpenUserPreferences("Preferences/Smart Tools");
        //    button.style.maxWidth = 28;
        //    var icon = button.Q<Image>();
        //    icon.style.maxHeight = 16;
        //    icon.style.maxWidth = 16;
        //    icon.style.marginBottom = 1;
        //    toolbar.Add(button);
        //}
        static void AddShowColumnsToggle(Toolbar toolbar)
        {
            var button = new EditorToolbarToggle
            {
                value = !Prefs.hideColumnsHeader,
                tooltip = "Show Columns",
                icon = (Texture2D)EditorGUIUtility.IconContent("Filter Icon").image,
            };
            button.RegisterValueChangedCallback(evt =>
            {
                Prefs.hideColumnsHeader = !evt.newValue;
                SmartHierarchyUI.ForceRepaintAll();
            });
            button.style.maxWidth = 28;
            var icon = button.Q<Image>();
            icon.style.maxHeight = 16;
            icon.style.maxWidth = 16;
            icon.style.marginTop = 1;
            toolbar.Add(button);
        }
    }
}