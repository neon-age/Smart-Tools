using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Unity.Hierarchy;
using Unity.Hierarchy.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Neonage.SmartTools
{
    // Vibecoded
    // TODO: make it work while dragging object
    // TODO: fix mouse over branch sticky
    [NoAutoStaticsCleanup]
    class HierarchyNestingBranches : SmartHierarchyModule
    {
        const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.FlattenHierarchy;
        const float ClickDragThresholdSqr = 16f; // 4px movement cancels branch click so item drag works

        float BaseIndent => view.BaseIndent;
        float IndentStep => view.IndentStep;

        static readonly Color LineDark = new(0.75f, 0.75f, 0.75f, 0.10f);
        static readonly Color LineLight = new(0.35f, 0.35f, 0.35f, 0.15f);
        static readonly Color HoverTintDark = new(1f, 1f, 1f, 0.08f);
        static readonly Color HoverTintLight = new(0f, 0f, 0f, 0.08f);
        static readonly Color StickyBaseDark = new(0.22f, 0.22f, 0.22f, 1f);
        static readonly Color StickyBaseLight = new(0.78f, 0.78f, 0.78f, 1f);

        static PropertyInfo FixedItemHeightProp, HeaderColsProp, VisibleListProp;
        static MemberInfo ColMapMember;
        static bool FixedHeightChecked, HeaderPropsChecked, VisibleListChecked;

        readonly struct ColumnAccessors
        {
            public readonly PropertyInfo MakeCell, BindCell, UnbindCell;
            public ColumnAccessors(Type t)
            {
                MakeCell = t.GetProperty("makeCell", AnyInstance);
                BindCell = t.GetProperty("bindCell", AnyInstance);
                UnbindCell = t.GetProperty("unbindCell", AnyInstance);
            }
        }
        static readonly Dictionary<Type, ColumnAccessors> ColAccessors = new();

        HierarchyWindow window => view.window;
        HierarchyView hierarchyView => view.hierarchyView.obj;
        readonly VisualElement canvas, stickyHost, stickyRow, stickyHoverTint;
        readonly HashSet<HierarchyViewItem> rows = new();
        readonly List<VisibleRow> sortedRows = new();
        readonly List<StickyCell> cells = new();
        readonly List<VisualElement> headerCols = new();
        readonly Dictionary<float, GuideSpan> lineSpans = new();
        readonly List<GuideSpan> highlightSpans = new();
        readonly EventCallback<GeometryChangedEvent> onContentGeom, onHeaderGeom;
        readonly Action refreshAction, focusStickyAction;

        ScrollView scrollView;
        VisualElement contentContainer, columnHeader, nameHeader, sceneHeader, collectionView;
        HierarchyViewItem stickyItem;

        HierarchyNode activeParent = HierarchyNode.Null, boundParent = HierarchyNode.Null, pressedParent = HierarchyNode.Null;
        int activeDepth = -1, boundIndex = -1, lastColsSig, pressedPointerId = -1;
        Vector2 lastPointer, pressStartPos;
        bool pointerInside, refreshQueued, repaintQueued, disposed, bannerVisible;
        float cachedRowHeight = 18f;

        sealed class StickyCell
        {
            public object Column;
            public VisualElement Container, Content;
            public Action<VisualElement, int> Bind, Unbind;
        }

        struct VisibleRow : IComparable<VisibleRow>
        {
            public HierarchyNode Node;
            public float XMin, Y0, Y1;
            public int Depth;
            public int CompareTo(VisibleRow other) => Y0.CompareTo(other.Y0);
        }

        struct GuideSpan
        {
            public float Y0, Y1;
        }

        public HierarchyNestingBranches(SmartHierarchyUI.HierarchyViewData viewData) : base(viewData)
        {
            var root = window?.rootVisualElement ?? hierarchyView;
            root.Query<VisualElement>()
                .Where(e => e.name is "branch-guide-canvas" or "branch-sticky-host")
                .ForEach(e => e.RemoveFromHierarchy());

            onContentGeom = _ => { CheckHeightChanged(); QueueRepaint(); };
            onHeaderGeom = _ => { SyncColumnWidths(); QueueRepaint(); };
            refreshAction = Refresh;
            focusStickyAction = FocusStickyHost;

            canvas = CreateOverlay(hierarchyView, "branch-guide-canvas", true);
            canvas.generateVisualContent += DrawGuides;

            stickyHost = CreateOverlay(hierarchyView, "branch-sticky-host", false);
            stickyHost.AddToClassList("unity-collection-view");
            stickyHost.focusable = true;
            stickyHost.style.overflow = Overflow.Hidden;
            stickyHost.style.visibility = Visibility.Hidden;

            stickyRow = CreateOverlay(stickyHost, "branch-sticky-row", false);
            stickyRow.AddToClassList("unity-collection-view__item");
            stickyRow.AddToClassList("unity-multi-column-view__row-container");
            stickyRow.style.height = Length.Percent(100f);
            stickyRow.style.minWidth = Length.Percent(100f);
            stickyRow.style.flexDirection = FlexDirection.Row;
            stickyRow.style.alignItems = Align.Center;

            stickyHoverTint = CreateOverlay(stickyHost, "branch-sticky-hover-tint", true);

            hierarchyView.RegisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            hierarchyView.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            hierarchyView.RegisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);
            hierarchyView.RegisterCallback<PointerCancelEvent>(OnPointerCancel, TrickleDown.TrickleDown);
            hierarchyView.RegisterCallback<DragUpdatedEvent>(OnDragUpdated, TrickleDown.TrickleDown);
            hierarchyView.RegisterCallback<WheelEvent>(OnWheel, TrickleDown.TrickleDown);
            hierarchyView.RegisterCallback<PointerLeaveEvent>(OnPointerLeave);
            hierarchyView.RegisterCallback<GeometryChangedEvent>(OnLayoutChanged);

            hierarchyView.Add(stickyHost);
            hierarchyView.Add(canvas);
            
            canvas.BringToFront();

            SetEnabledState(Prefs.showNestingBranches);
            if (Prefs.showNestingBranches)
            {
                CheckHeightChanged();
                QueueRefresh();
                QueueRepaint();
            }

            if (Prefs.showNestingBranches)
                QueueRefresh();
            else
                SetEnabledState(false);
        }
        public override void Dispose()
        {
        }

        public override void OnEditorUpdate()
        {
            if (!disposed && hierarchyView.panel != null && Prefs.showNestingBranches)
                CheckHeightChanged();
        }

        public override void OnHierarchyChanged()
        {
            if (disposed || hierarchyView.panel == null || !Prefs.showNestingBranches || activeParent == HierarchyNode.Null) return;
            UnbindSticky();
            QueueRefresh();
        }

        public override void OnBindViewItem(HierarchyViewItem row)
        {
            if (disposed || stickyRow.Contains(row) || row == stickyItem) return;
            rows.Add(row);
            QueueRepaint();
            if (activeParent != HierarchyNode.Null) QueueRefresh();
        }

        public override void OnUnbindViewItem(HierarchyViewItem row)
        {
            if (!disposed && rows.Remove(row)) QueueRepaint();
        }

        public override void OnForcedRepaint()
        {
            if (disposed || hierarchyView.panel == null) return;

            bool enabled = Prefs.showNestingBranches;
            SetEnabledState(enabled);
            if (!enabled) return;

            CheckHeightChanged();
            QueueRepaint();
            QueueRefresh();
        }

        void SetEnabledState(bool enabled)
        {
            canvas.style.display = enabled ? DisplayStyle.Flex : DisplayStyle.None;
            if (!enabled)
            {
                pointerInside = false;
                ClearPress();
                HideBanner(true);
            }
        }

        static VisualElement CreateOverlay(VisualElement parent, string name, bool stretch)
        {
            var el = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            el.style.position = Position.Absolute;
            el.style.left = el.style.top = 0f;
            if (stretch) el.style.right = el.style.bottom = 0f;
            parent.Add(el);
            return el;
        }

        static void DisablePicking(VisualElement el)
        {
            el.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < el.childCount; i++) DisablePicking(el[i]);
        }

        static void ForceColumnContentVisible(VisualElement el)
        {
            if (el == null || el is TextField || el is TextInputBaseField<string> ||
                el.ClassListContains("unity-base-text-field") || el.ClassListContains("unity-text-field"))
                return;

            if (el.style.display == DisplayStyle.None)
                el.style.display = DisplayStyle.Flex;
            if (el.style.opacity.keyword == StyleKeyword.Null && el.style.opacity.value == 0f)
                el.style.opacity = 1f;

            for (int i = 0; i < el.childCount; i++)
                ForceColumnContentVisible(el[i]);
        }

        static void AddQuad(Painter2D p, float x0, float y0, float x1, float y1)
        {
            p.MoveTo(new Vector2(x0, y0));
            p.LineTo(new Vector2(x1, y0));
            p.LineTo(new Vector2(x1, y1));
            p.LineTo(new Vector2(x0, y1));
            p.ClosePath();
        }

        static bool TryGetDepth(HierarchyViewModel vm, in HierarchyNode node, out int depth)
        {
            if (vm == null || node == HierarchyNode.Null || !vm.Contains(node)) { depth = -1; return false; }
            depth = vm.GetDepth(node);
            return depth >= 0;
        }

        void QueueRepaint()
        {
            if (!disposed && !repaintQueued && Prefs.showNestingBranches)
            {
                repaintQueued = true;
                canvas.MarkDirtyRepaint();
            }
        }

        void QueueRefresh()
        {
            if (!disposed && !refreshQueued && Prefs.showNestingBranches)
            {
                refreshQueued = true;
                hierarchyView.schedule.Execute(refreshAction);
            }
        }

        void FocusStickyHost()
        {
            if (!disposed && stickyHost.panel != null)
                stickyHost.Focus();
        }

        void OnScrolled(float _) 
        { 
            ClearPress(); 
            QueueRepaint(); 
            if (activeParent != HierarchyNode.Null || pointerInside)
                QueueRefresh(); 
            }
        void OnWheel(WheelEvent evt) 
        { 
            if (!Prefs.showNestingBranches) 
                return;
            if (DragAndDrop.objectReferences.Length > 0)
                return;
            pointerInside = true; 
            lastPointer = evt.originalMousePosition; 
            QueueRepaint(); 
            QueueRefresh(); 
        }
        void OnPointerLeave(PointerLeaveEvent _) 
        { 
            pointerInside = false; 
            ClearPress(); 
            SetBranch(HierarchyNode.Null, -1); 
        }

        void OnPointerMove(PointerMoveEvent evt)
        {
            if (!Prefs.showNestingBranches) return;
            pointerInside = true;
            lastPointer = evt.position;

            if (pressedParent != HierarchyNode.Null && evt.pointerId == pressedPointerId &&
                ((Vector2)evt.position - pressStartPos).sqrMagnitude > ClickDragThresholdSqr)
            {
                ClearPress();
            }

            UpdateHover(evt.position);
        }

        void OnLayoutChanged(GeometryChangedEvent evt)
        {
            if (!Prefs.showNestingBranches) return;
            if (evt.target is VisualElement ve && (ve == stickyHost || stickyHost.Contains(ve) || ve == canvas)) return;
            CheckHeightChanged();
            QueueRepaint();
            if (evt.newRect.size != evt.oldRect.size) QueueRefresh();
        }

        void ClearPress()
        {
            pressedParent = HierarchyNode.Null;
            pressedPointerId = -1;
        }

        void OnPointerCancel(PointerCancelEvent evt)
        {
            if (evt.pointerId == pressedPointerId) ClearPress();
        }

        void OnDragUpdated(DragUpdatedEvent _) => ClearPress();

        void OnPointerDown(PointerDownEvent evt)
        {
            if (!Prefs.showNestingBranches || evt.button != 0 || hierarchyView.Filtering || hierarchyView.Source == null || !hierarchyView.Source.IsCreated)
            {
                ClearPress();
                return;
            }

            UpdateHover(evt.position);
            if (activeParent == HierarchyNode.Null || hierarchyView.ViewModel == null || !hierarchyView.ViewModel.Contains(activeParent))
            {
                ClearPress();
                return;
            }

            pressedParent = activeParent;
            pressedPointerId = evt.pointerId;
            pressStartPos = evt.position;

            // Steal focus to stickyHost even when the banner is hidden, while letting
            // PointerDownEvent propagate so item drag-and-drop still initiates.
            FocusStickyHost();
            hierarchyView.schedule.Execute(focusStickyAction);
        }

        void OnPointerUp(PointerUpEvent evt)
        {
            if (pressedParent == HierarchyNode.Null || evt.button != 0 || evt.pointerId != pressedPointerId) return;

            var target = pressedParent;
            bool withinClickThreshold = ((Vector2)evt.position - pressStartPos).sqrMagnitude <= ClickDragThresholdSqr;
            ClearPress();

            if (!withinClickThreshold || !Prefs.showNestingBranches || hierarchyView.Filtering || hierarchyView.Source == null || !hierarchyView.Source.IsCreated) return;

            UpdateHover(evt.position);
            if (activeParent == target && hierarchyView.ViewModel != null && hierarchyView.ViewModel.Contains(target))
            {
                hierarchyView.SetSelection(target);
                FocusStickyHost();
                hierarchyView.schedule.Execute(focusStickyAction);
                QueueRepaint();
                UpdateBanner();
                evt.StopPropagation();
            }
        }

        float GetFixedItemHeight()
        {
            if (collectionView?.panel == null)
            {
                collectionView = hierarchyView.Q(className: "unity-collection-view");
                if (!FixedHeightChecked && collectionView != null)
                {
                    FixedItemHeightProp = collectionView.GetType().GetProperty("fixedItemHeight", AnyInstance);
                    FixedHeightChecked = true;
                }
            }

            if (FixedItemHeightProp?.GetValue(collectionView) is float h && h > 0f)
                cachedRowHeight = h;

            return cachedRowHeight;
        }

        void CheckHeightChanged()
        {
            float prev = cachedRowHeight;
            float cur = GetFixedItemHeight();
            if (!Mathf.Approximately(prev, cur))
            {
                ApplyBannerHeight(cur);
                QueueRepaint();
                if (activeParent != HierarchyNode.Null) UpdateBanner();
            }
        }

        void ApplyBannerHeight(float h)
        {
            stickyHost.style.height = h;
            stickyHost.style.minHeight = h;
            stickyHost.style.maxHeight = h;
        }

        static bool TryGetRowBand(HierarchyViewItem r, float rowHeight, out float xMin, out float yMin, out float yMax)
        {
            xMin = yMin = yMax = 0f;
            if (r?.panel == null) return false;

            var wb = r.worldBound;
            if (wb.width <= 0f || wb.height <= 0f || float.IsNaN(wb.yMin)) return false;

            xMin = wb.xMin;
            yMin = wb.center.y - rowHeight * 0.5f;
            yMax = yMin + rowHeight;
            return true;
        }

        void EnsureElements()
        {
            if (scrollView?.panel == null)
            {
                if (scrollView != null)
                {
                    scrollView.verticalScroller.valueChanged -= OnScrolled;
                    scrollView.horizontalScroller.valueChanged -= OnScrolled;
                }
                contentContainer?.UnregisterCallback(onContentGeom);

                scrollView = hierarchyView.Q<ScrollView>();
                contentContainer = scrollView?.contentContainer;
                if (scrollView != null)
                {
                    scrollView.verticalScroller.valueChanged += OnScrolled;
                    scrollView.horizontalScroller.valueChanged += OnScrolled;
                    contentContainer?.RegisterCallback(onContentGeom);
                }
            }

            if (columnHeader?.panel == null)
            {
                columnHeader?.UnregisterCallback(onHeaderGeom);
                columnHeader = hierarchyView.Q(className: "unity-multi-column-header");
                columnHeader?.RegisterCallback(onHeaderGeom);
                if (!HeaderPropsChecked && columnHeader != null)
                {
                    var ht = columnHeader.GetType();
                    HeaderColsProp = ht.GetProperty("columns", AnyInstance);
                    ColMapMember = (MemberInfo)ht.GetProperty("columnElementMap", AnyInstance)
                                   ?? ht.GetField("columnElementMap", AnyInstance);
                    HeaderPropsChecked = true;
                }
            }

            if (sceneHeader?.panel == null)
                sceneHeader = hierarchyView.Q(className: "unity-hierarchy-view__scene-header") ?? hierarchyView.parent?.Q(className: "unity-hierarchy-view__scene-header");

            RebuildCellsIfNeeded();
            SyncColumnWidths();
        }

        IEnumerable GetVisibleColumns()
        {
            var colsObj = HeaderColsProp?.GetValue(columnHeader);
            if (colsObj == null) return null;
            if (!VisibleListChecked)
            {
                VisibleListProp = colsObj.GetType().GetProperty("visibleList", AnyInstance);
                VisibleListChecked = true;
            }
            return VisibleListProp?.GetValue(colsObj) as IEnumerable;
        }

        void RebuildCellsIfNeeded()
        {
            var visibleCols = GetVisibleColumns();
            int sig = 17;
            if (visibleCols != null)
            {
                foreach (var c in visibleCols)
                    if (c != null) sig = sig * 31 + c.GetHashCode();
            }

            if (sig == lastColsSig && (cells.Count > 0 || stickyItem != null)) return;
            lastColsSig = sig;

            UnbindSticky();
            cells.Clear();
            stickyItem = null;
            nameHeader = null;
            stickyRow.Clear();

            if (visibleCols != null)
            {
                foreach (var col in visibleCols)
                {
                    if (col == null) continue;
                    var ct = col.GetType();
                    if (!ColAccessors.TryGetValue(ct, out var acc))
                    {
                        acc = new ColumnAccessors(ct);
                        ColAccessors[ct] = acc;
                    }

                    var make = acc.MakeCell?.GetValue(col) as Func<VisualElement>;
                    var bind = acc.BindCell?.GetValue(col) as Action<VisualElement, int>;
                    var unbind = acc.UnbindCell?.GetValue(col) as Action<VisualElement, int>;
                    if (make == null || bind == null) continue;

                    var content = make();
                    if (content == null) continue;

                    content.style.flexGrow = 1f;
                    content.style.width = StyleKeyword.Auto;

                    var container = new VisualElement
                    {
                        name = "sticky-cell-container",
                        pickingMode = PickingMode.Ignore,
                        style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, overflow = Overflow.Hidden, flexShrink = 0f, flexGrow = 0f, height = Length.Percent(100f) }
                    };
                    container.AddToClassList("unity-multi-column-view__cell");
                    container.Add(content);
                    DisablePicking(container);
                    stickyRow.Add(container);

                    stickyItem ??= content.Q<HierarchyViewItem>() ?? content as HierarchyViewItem;
                    cells.Add(new StickyCell { Column = col, Container = container, Content = content, Bind = bind, Unbind = unbind });
                }
            }

            if (cells.Count == 0 && Activator.CreateInstance(typeof(HierarchyViewItem), true) is HierarchyViewItem fallback)
            {
                stickyItem = fallback;
                stickyItem.name = "branch-sticky-item";
                DisablePicking(stickyItem);
                stickyRow.Add(stickyItem);
            }
        }

        void SyncColumnWidths()
        {
            if (cells.Count == 0 || columnHeader == null) return;

            var map = ColMapMember switch
            {
                PropertyInfo p => p.GetValue(columnHeader) as IDictionary,
                FieldInfo f => f.GetValue(columnHeader) as IDictionary,
                _ => null
            };

            headerCols.Clear();
            if (map == null)
            {
                columnHeader.Query(className: "unity-multi-column-header__column").ForEach(hc =>
                {
                    if (hc != null && !hc.ClassListContains("unity-multi-column-header__column--filler"))
                        headerCols.Add(hc);
                });
            }

            nameHeader = null;
            for (int i = 0; i < cells.Count; i++)
            {
                var cell = cells[i];
                var hc = (map != null && map.Contains(cell.Column))
                    ? map[cell.Column] as VisualElement
                    : (i < headerCols.Count ? headerCols[i] : null);

                if (stickyItem != null && (cell.Content == stickyItem || cell.Content.Contains(stickyItem)))
                    nameHeader = hc;

                bool visible = hc != null && hc.resolvedStyle.display != DisplayStyle.None && hc.worldBound.width > 0f;
                cell.Container.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (visible) cell.Container.style.width = hc.worldBound.width;
            }
        }

        void UnbindSticky()
        {
            if (boundIndex < 0) return;
            for (int i = 0; i < cells.Count; i++)
                try { cells[i].Unbind?.Invoke(cells[i].Content, boundIndex); } catch { }
            boundIndex = -1;
            boundParent = HierarchyNode.Null;
        }

        void Refresh()
        {
            refreshQueued = false;
            if (disposed || hierarchyView.panel == null || !Prefs.showNestingBranches) return;

            EnsureElements();
            var vm = hierarchyView.ViewModel;
            rows.RemoveWhere(r => r?.panel == null || vm == null || !vm.Contains(r.Node));

            canvas.BringToFront();
            QueueRepaint();
            if (pointerInside) UpdateHover(lastPointer);
            if (activeParent != HierarchyNode.Null) UpdateBanner();
        }

        void UpdateHover(Vector2 pos)
        {
            float rowHeight = GetFixedItemHeight();
            if (!Prefs.showNestingBranches || hierarchyView.Filtering || hierarchyView.Source == null || !hierarchyView.Source.IsCreated || pos.y < GetContentTopY(rowHeight) ||
                (bannerVisible && stickyHost.worldBound.Contains(pos)))
            {
                SetBranch(HierarchyNode.Null, -1);
                return;
            }

            var vm = hierarchyView.ViewModel;
            foreach (var r in rows)
            {
                if (!TryGetRowBand(r, rowHeight, out float xMin, out float yMin, out float yMax)) continue;
                if (pos.y < yMin || pos.y >= yMax) continue;

                if (!TryGetDepth(vm, r.Node, out int rowDepth) || rowDepth <= 1) break;
                float centeredX = (pos.x - xMin - BaseIndent) + IndentStep * 0.5f;
                if (centeredX < IndentStep || centeredX >= rowDepth * IndentStep) break;

                int depth = Mathf.Clamp(Mathf.FloorToInt(centeredX / IndentStep), 1, rowDepth - 1);
                SetBranch(ResolveAncestor(vm, r.Node, depth), depth);
                return;
            }

            SetBranch(HierarchyNode.Null, -1);
        }

        void SetBranch(HierarchyNode ancestor, int depth)
        {
            if (ancestor == activeParent && depth == activeDepth) return;
            activeParent = ancestor;
            activeDepth = depth;
            QueueRepaint();
            UpdateBanner();
        }

        float GetContentTopY(float rowHeight)
        {
            float top = (columnHeader?.panel != null && columnHeader.resolvedStyle.display != DisplayStyle.None && columnHeader.worldBound.height > 0f)
                ? columnHeader.worldBound.yMax
                : (scrollView?.panel != null ? scrollView.worldBound.yMin : hierarchyView.worldBound.yMin);

            if (sceneHeader?.panel != null && sceneHeader.resolvedStyle.display != DisplayStyle.None &&
                sceneHeader.worldBound.height > 0f && !float.IsNaN(sceneHeader.worldBound.yMax))
                top = Mathf.Max(top, sceneHeader.worldBound.yMax);

            var vm = hierarchyView.ViewModel;
            if (vm != null)
            {
                foreach (var r in rows)
                {
                    if (!TryGetRowBand(r, rowHeight, out _, out float yMin, out float yMax) || !TryGetDepth(vm, r.Node, out int d)) continue;
                    if (d == 0 && yMin <= top + 4f && yMax > top) top = yMax;
                }
            }
            return top;
        }

        static int GetVisibleIndex(HierarchyViewModel vm, in HierarchyNode target)
        {
            int index = 0;
            foreach (var node in vm)
            {
                if (node == target) return index;
                index++;
            }
            return -1;
        }

        void UpdateBanner()
        {
            var vm = hierarchyView.ViewModel;
            if (!Prefs.showNestingBranches || activeParent == HierarchyNode.Null || hierarchyView.Source == null || !hierarchyView.Source.IsCreated ||
                activeParent == hierarchyView.Source.Root || activeDepth < 1 || vm == null || !vm.Contains(activeParent))
            {
                HideBanner(true);
                return;
            }

            EnsureElements();
            float rowHeight = GetFixedItemHeight();
            float contentTopY = GetContentTopY(rowHeight);

            var vp = scrollView?.contentViewport;
            float vpBottom = (vp?.panel != null && !float.IsNaN(vp.worldBound.yMax)) ? vp.worldBound.yMax : hierarchyView.worldBound.yMax;
            foreach (var r in rows)
            {
                if (r?.panel == null || r.Node != activeParent) continue;
                if (TryGetRowBand(r, rowHeight, out _, out float yMin, out float yMax) &&
                    yMin >= contentTopY - rowHeight * 0.5f && yMax <= vpBottom + rowHeight * 0.5f)
                {
                    HideBanner();
                    return;
                }
            }

            int rowIndex = (boundParent == activeParent && boundIndex >= 0) ? boundIndex : GetVisibleIndex(vm, activeParent);
            if (rowIndex < 0) { HideBanner(); return; }

            if (boundParent != activeParent || boundIndex != rowIndex)
            {
                UnbindSticky();
                boundParent = activeParent;
                boundIndex = rowIndex;

                if (cells.Count > 0)
                {
                    for (int i = 0; i < cells.Count; i++)
                    {
                        var cell = cells[i];
                        cell.Bind(cell.Content, rowIndex);

                        if (stickyItem == null || (cell.Content != stickyItem && !cell.Content.Contains(stickyItem)))
                            ForceColumnContentVisible(cell.Content);
                    }

                    if (stickyItem != null)
                    {
                        if (stickyItem.Toggle != null) stickyItem.Toggle.style.display = DisplayStyle.None;
                        if (stickyItem.Icon != null) stickyItem.Icon.style.marginLeft = -8f;
                    }
                    DisablePicking(stickyRow);
                }
                else if (stickyItem != null && TryGetDepth(vm, activeParent, out int parentDepth))
                {
                    stickyItem.style.paddingLeft = BaseIndent + parentDepth * IndentStep - 8f;
                    if (stickyItem.Toggle != null) stickyItem.Toggle.style.display = DisplayStyle.None;
                    if (stickyItem.Name != null) stickyItem.Name.text = hierarchyView.Source.GetName(activeParent);
                    if (stickyItem.Icon != null)
                        stickyItem.Icon.style.backgroundImage = new StyleBackground(EditorGUIUtility.IconContent("GameObject Icon").image as Texture2D);
                }
            }

            float viewTop = hierarchyView.worldBound.yMin, viewLeft = hierarchyView.worldBound.xMin;
            float hostLeft = (vp?.panel != null && !float.IsNaN(vp.worldBound.xMin)) ? vp.worldBound.xMin - viewLeft : 0f;
            float hostWidth = (vp?.panel != null && !float.IsNaN(vp.worldBound.width)) ? vp.worldBound.width : hierarchyView.worldBound.width;

            var vs = scrollView?.verticalScroller;
            if (vs?.panel != null && vs.resolvedStyle.display != DisplayStyle.None && vs.worldBound.width > 0f && !float.IsNaN(vs.worldBound.xMin))
            {
                float maxRight = (vs.worldBound.xMin - viewLeft) - hostLeft;
                if (maxRight > 0f) hostWidth = Mathf.Min(hostWidth, maxRight);
            }

            bool isPro = EditorGUIUtility.isProSkin;
            bool selected = vm.HasFlags(activeParent, HierarchyNodeFlags.Selected);
            stickyRow.EnableInClassList("unity-collection-view__item--selected", selected);
            stickyHost.style.backgroundColor = isPro ? StickyBaseDark : StickyBaseLight;
            stickyHoverTint.style.backgroundColor = isPro ? HoverTintDark : HoverTintLight;
            stickyRow.style.left = -(scrollView?.scrollOffset.x ?? 0f);

            bool wasVisible = bannerVisible;
            stickyHost.style.left = hostLeft;
            stickyHost.style.top = Mathf.Floor(contentTopY - viewTop);
            stickyHost.style.width = Mathf.Floor(hostWidth);
            ApplyBannerHeight(rowHeight);

            if (!wasVisible)
            {
                bannerVisible = true;
                stickyHost.style.visibility = Visibility.Visible;
                stickyHost.BringToFront();
                canvas.BringToFront();
                QueueRepaint();
            }

            if (selected && EditorWindow.focusedWindow == window)
                stickyHost.Focus();
        }

        void HideBanner(bool clearActive = false)
        {
            bool wasVisible = bannerVisible;
            if (clearActive) { activeParent = HierarchyNode.Null; activeDepth = -1; }
            bannerVisible = false;
            stickyHost.style.visibility = Visibility.Hidden;
            if (wasVisible) QueueRepaint();
        }

        void DrawGuides(MeshGenerationContext mgc)
        {
            repaintQueued = false;
            if (disposed || !Prefs.showNestingBranches)
            {
                SetEnabledState(false);
                return;
            }
            if (hierarchyView.Filtering || hierarchyView.Source == null || !hierarchyView.Source.IsCreated || rows.Count == 0) return;

            float rowHeight = GetFixedItemHeight();
            if (bannerVisible)
                ApplyBannerHeight(rowHeight);

            var vm = hierarchyView.ViewModel;
            var cw = canvas.worldBound;
            if (vm == null || cw.width <= 0f || cw.height <= 0f || float.IsNaN(cw.xMin)) return;

            var vp = scrollView?.contentViewport;
            var clip = (vp?.panel != null && !float.IsNaN(vp.worldBound.xMin) && vp.worldBound.width > 0f) ? vp.worldBound : cw;

            var vpLeft = clip.xMin - cw.xMin;
            var vpRight = clip.xMax - cw.xMin;
            var vs = scrollView?.verticalScroller;
            if (vs?.panel != null && vs.resolvedStyle.display != DisplayStyle.None && vs.worldBound.width > 0f)
                vpRight = Mathf.Min(vpRight, vs.worldBound.xMin - cw.xMin);

            var minWorldY = GetContentTopY(rowHeight);
            if (bannerVisible && stickyHost.panel != null && stickyHost.worldBound.height > 0f)
                minWorldY = Mathf.Max(minWorldY, stickyHost.worldBound.yMax);

            var clipTop = Mathf.Max(clip.yMin - cw.yMin, minWorldY - cw.yMin);
            var clipBottom = clip.yMax - cw.yMin;
            if (vpRight <= vpLeft || clipBottom <= clipTop) return;

            float clipLeft = vpLeft, clipRight = vpRight;
            if (nameHeader?.panel != null && nameHeader.resolvedStyle.display != DisplayStyle.None && nameHeader.worldBound.width > 0f)
            {
                clipLeft = Mathf.Max(clipLeft, nameHeader.worldBound.xMin - cw.xMin);
                clipRight = Mathf.Min(clipRight, nameHeader.worldBound.xMax - cw.xMin);
            }

            sortedRows.Clear();
            foreach (var r in rows)
            {
                if (!TryGetRowBand(r, rowHeight, out var xMin, out var wy0, out var wy1)) continue;
                if (!TryGetDepth(vm, r.Node, out int depth)) continue;

                var y0 = Mathf.Max(wy0 - cw.yMin, clipTop);
                var y1 = Mathf.Min(wy1 - cw.yMin, clipBottom);
                if (y1 > y0)
                    sortedRows.Add(new VisibleRow { Node = r.Node, XMin = xMin, Y0 = y0, Y1 = y1, Depth = depth });
            }
            if (sortedRows.Count == 0) return;
            sortedRows.Sort();

            var p = mgc.painter2D;
            var isPro = EditorGUIUtility.isProSkin;
            var hasActive = activeParent != HierarchyNode.Null && activeDepth >= 1 && vm.Contains(activeParent);
            var highlightX = float.NaN;
            var hasParentBand = false;

            lineSpans.Clear();
            highlightSpans.Clear();

            p.fillColor = isPro ? LineDark : LineLight;
            p.BeginPath();

            for (int idx = 0; idx < sortedRows.Count; idx++)
            {
                var row = sortedRows[idx];

                if (hasActive && row.Node == activeParent)
                {
                    hasParentBand = true;
                    highlightSpans.Add(new GuideSpan { Y0 = row.Y0, Y1 = row.Y1 });
                }

                if (row.Depth <= 1 || clipRight <= clipLeft) continue;

                var baseX = (row.XMin - cw.xMin) + BaseIndent;
                var inActive = hasActive && row.Depth > activeDepth && ResolveAncestor(vm, row.Node, activeDepth) == activeParent;

                for (int i = 1; i < row.Depth; i++)
                {
                    float x = Mathf.Floor(baseX + i * IndentStep);
                    if (x < clipLeft || x + 1f > clipRight) continue;

                    if (inActive && i == activeDepth)
                    {
                        if (float.IsNaN(highlightX))
                        {
                            highlightX = x;
                            highlightSpans.Add(new GuideSpan { Y0 = row.Y0, Y1 = row.Y1 });
                        }
                        else
                        {
                            var last = highlightSpans[^1];
                            if (row.Y0 <= last.Y1 + 2f)
                            {
                                last.Y1 = Mathf.Max(last.Y1, row.Y1);
                                highlightSpans[^1] = last;
                            }
                            else
                            {
                                highlightSpans.Add(new GuideSpan { Y0 = row.Y0, Y1 = row.Y1 });
                            }
                        }
                        continue;
                    }

                    if (lineSpans.TryGetValue(x, out var span))
                    {
                        if (row.Y0 <= span.Y1 + 2f)
                        {
                            span.Y1 = Mathf.Max(span.Y1, row.Y1);
                            lineSpans[x] = span;
                            continue;
                        }
                        AddQuad(p, x, Mathf.Floor(span.Y0), x + 1f, Mathf.Ceil(span.Y1));
                    }

                    lineSpans[x] = new GuideSpan { Y0 = row.Y0, Y1 = row.Y1 };
                }
            }

            foreach (var kv in lineSpans)
                AddQuad(p, kv.Key, Mathf.Floor(kv.Value.Y0), kv.Key + 1f, Mathf.Ceil(kv.Value.Y1));
            p.Fill();

            int startIdx = 0;
            if (hasParentBand)
            {
                p.fillColor = isPro ? HoverTintDark : HoverTintLight;
                p.BeginPath();
                AddQuad(p, vpLeft, Mathf.Floor(highlightSpans[0].Y0), vpRight, Mathf.Ceil(highlightSpans[0].Y1));
                p.Fill();
                startIdx = 1;
            }

            if (startIdx >= highlightSpans.Count || float.IsNaN(highlightX)) return;

            p.fillColor = Color.white * 0.9f;
            p.BeginPath();
            for (int i = startIdx; i < highlightSpans.Count; i++)
                AddQuad(p, highlightX, Mathf.Floor(highlightSpans[i].Y0), highlightX + 1f, Mathf.Ceil(highlightSpans[i].Y1));
            p.Fill();
        }

        static HierarchyNode ResolveAncestor(HierarchyViewModel vm, HierarchyNode node, int targetDepth)
        {
            if (!TryGetDepth(vm, node, out int d)) return HierarchyNode.Null;
            for (; d > targetDepth; d--)
            {
                node = vm.GetParent(node);
                if (node == HierarchyNode.Null || !vm.Contains(node)) return HierarchyNode.Null;
            }
            return node;
        }
    }
}
