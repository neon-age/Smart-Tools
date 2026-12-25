using System;
using System.Collections;
using System.Reflection;
using Unity.Hierarchy;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Neonage.SmartTools
{
    // It intercepts CollectionView.dragAndDropUpdate + handleDrop to offset mouse position and hover bar + sibling marker when dragging object.
    // This is needed because some genius at Unity uses constants for interface in year 2026 (HierarchyViewItem.k_IndentWidth = 14).
    // What makes it even worse is that they reject dragging outside Name column (which is also hardcoded),
    // this causes rejection to happen prematurely on the right side because of offset.
    // To fix this, we have to temporarily modify row layout in memory before invoking original method.
    // We run this even on default indent step to allow full drag area to the right (tho left columns still reject).
    // TODO: there is a strange bar offset issue when dragging on the left side that I (and AI...) can't figure out, but it's not critical... 
    // TODO: not consistent with Compact Base Indent.
    [NoAutoStaticsCleanup]
    class HierarchyCustomIndentStep : SmartHierarchyModule
    {
        VisualElement collectionView;
        VisualElement hoverBar;
        VisualElement siblingMarker;
        Delegate dragAndDropUpdateOriginal;
        Delegate handleDropOriginal;
        object dragHandler;

        static readonly MethodInfo InterceptMethod = typeof(HierarchyCustomIndentStep).GetMethod(nameof(InterceptDragCallback), BindingFlags.Static | BindingFlags.NonPublic);

        class HookContext
        {
            public HierarchyCustomIndentStep owner;
            public HierarchyView hierarchyView;
            public Func<HandleDragAndDropArgs, DragVisualMode> originalMethod;
            public bool isDragAndDropUpdate;
        }

        internal HierarchyCustomIndentStep(SmartHierarchyUI.HierarchyViewData viewData) : base(viewData)
        {
            var hierarchyView = viewData.hierarchyView.obj;
            
            collectionView = R.HierarchyView.m_CollectionView.GetValue(hierarchyView) as VisualElement;
            dragHandler = R.HierarchyView.m_DragHandler?.GetValue(hierarchyView);

            dragAndDropUpdateOriginal = R.CollectionView.dragAndDropUpdate.GetValue(collectionView) as Delegate;
            handleDropOriginal = R.CollectionView.handleDrop.GetValue(collectionView) as Delegate;

            WrapDelegate(hierarchyView, R.CollectionView.dragAndDropUpdate, dragAndDropUpdateOriginal, isDragAndDropUpdate: true);
            WrapDelegate(hierarchyView, R.CollectionView.handleDrop, handleDropOriginal, isDragAndDropUpdate: false);
        }

        public override void Dispose()
        {
            if (collectionView != null)
            {
                if (dragAndDropUpdateOriginal != null)
                    R.CollectionView.dragAndDropUpdate.SetValue(collectionView, dragAndDropUpdateOriginal);
                if (handleDropOriginal != null)
                    R.CollectionView.handleDrop.SetValue(collectionView, handleDropOriginal);
            }
            ResetTranslate(hoverBar);
            ResetTranslate(siblingMarker);
        }
        static void ResetTranslate(VisualElement element)
        {
            if (element != null)
                element.style.translate = new StyleTranslate(StyleKeyword.Null);
        }

        void WrapDelegate(HierarchyView hierarchyView, FieldInfo field, Delegate original, bool isDragAndDropUpdate)
        {
            var originalMethod = (Func<HandleDragAndDropArgs, DragVisualMode>)original;
            var ctx = new HookContext() { owner = this, hierarchyView = hierarchyView, originalMethod = originalMethod, isDragAndDropUpdate = isDragAndDropUpdate };
            field.SetValue(collectionView, Delegate.CreateDelegate(field.FieldType, ctx, InterceptMethod));
        }

        void SetupVisualElements()
        {
            if (hoverBar == null)
            {
                hoverBar = R.HierarchyViewDragHandler.m_DragHoverBar?.GetValue(dragHandler) as VisualElement;
                hoverBar?.RegisterCallback<GeometryChangedEvent>(OnHoverBarGeometryChanged);
            }
            if (siblingMarker == null)
            {
                siblingMarker = R.HierarchyViewDragHandler.m_DragHoverSiblingMarker?.GetValue(dragHandler) as VisualElement;
                siblingMarker?.RegisterCallback<GeometryChangedEvent>(OnHoverBarGeometryChanged);
            }
        }

        void OnHoverBarGeometryChanged(GeometryChangedEvent evt) 
        {
            if (evt.target is VisualElement element)
            {
                if (!view.IsDefaultIndentStep)
                {
                    var marginLeft = element.style.marginLeft.value.value;
                    var columnOffset = view.nameColumn.layout.x;
                    var offset = marginLeft - (marginLeft * view.IndentStep01);
                    offset += columnOffset * view.IndentStep01 - columnOffset;
                    offset -= view.BaseIndentOffset * 1.35f; // not sure why, looks more consistent

                    element.style.translate = new Translate(-offset, 0, 0);
                }
            }
        }

        void OnDragAndDropUpdate(ref HandleDragAndDropArgs args)
        {
            SetupVisualElements();

            if (hoverBar != null)
                hoverBar.style.width = 2000;

            if (!view.IsDefaultIndentStep)
            {
                ModifyDragAndDropArgs(ref args, (ref Vector2 position) =>
                {
                    var columnOffset = view.nameColumn.layout.x;
                    position.x = columnOffset + (position.x - columnOffset - view.BaseIndentOffset) / view.IndentStep01;
                });
            }
            else
            {
                ResetTranslate(hoverBar);
                ResetTranslate(siblingMarker);
            }
        }

        static DragVisualMode InterceptDragCallback(HookContext ctx, HandleDragAndDropArgs args)
        {
            var x = ctx.owner;
            x.OnDragAndDropUpdate(ref args);
            try
            {
                return x.InvokeOriginalMethodWithExpandedDragArea(x.view.hierarchyView, args, ctx.originalMethod);
            }
            catch
            {
                return ctx.originalMethod.Invoke(args);
            }
        }

        DragVisualMode InvokeOriginalMethodWithExpandedDragArea(
            HierarchyView hierarchyView,
            HandleDragAndDropArgs args,
            Func<HandleDragAndDropArgs, DragVisualMode> originalMethod)
        {
            var listView = R.HierarchyView.m_CollectionView.GetValue(hierarchyView);
            var itemsSource = R.CollectionView.itemsSource.GetValue(listView) as IList;
            int count = itemsSource.Count;
            if (count == 0)
                return originalMethod.Invoke(args);

            var targetIndex = Mathf.Clamp(args.insertAtIndex, 0, count - 1);
            var rowRoot = R.CollectionView.GetRootElementForIndex.Invoke(listView, new object[] { targetIndex }) as VisualElement;
            var viewItem = R.VisualElement.Wrap(FindHierarchyViewItem(rowRoot));
            if (viewItem.obj == null)
                return originalMethod.Invoke(args);

            var prevLayout = viewItem.manualLayout;
            var wasLayoutManual = viewItem.isLayoutManual;
            try
            {
                viewItem.manualLayout.width += 2000;
                viewItem.isLayoutManual = true;
                return originalMethod.Invoke(args);
            }
            finally
            {
                viewItem.isLayoutManual = wasLayoutManual;
                viewItem.manualLayout = prevLayout;
            }
        }

        static VisualElement FindHierarchyViewItem(VisualElement root)
        {
            if (root == null || root.GetType() == typeof(HierarchyViewItem))
                return root;
            int childCount = root.hierarchy.childCount;
            for (int i = 0; i < childCount; i++)
            {
                var found = FindHierarchyViewItem(root.hierarchy[i]);
                if (found != null)
                    return found;
            }
            return null;
        }

        delegate void ModifyDragAndDropArgsDelegate(ref Vector2 position);
        static void ModifyDragAndDropArgs(ref HandleDragAndDropArgs args, ModifyDragAndDropArgsDelegate action)
        {
            var argsBoxed = (object)args;
            var position = (Vector2)R.HandleDragAndDropArgs.position.GetValue(argsBoxed);
            {
                action.Invoke(ref position);
            }
            R.HandleDragAndDropArgs.position.SetValue(argsBoxed, position);
            args = (HandleDragAndDropArgs)argsBoxed;
        }
    }
}
