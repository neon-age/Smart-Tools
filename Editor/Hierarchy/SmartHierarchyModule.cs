using System;
using Unity.Hierarchy;
using UnityEngine;

namespace Neonage.SmartTools
{
    internal abstract class SmartHierarchyModule : IDisposable
    {
        public SmartHierarchyUI.HierarchyViewData view { get; private set; }

        public SmartHierarchyModule(SmartHierarchyUI.HierarchyViewData viewData)
        {
            this.view = viewData;
        }

        protected SmartToolsPrefs.Hierarchy Prefs => view.prefs;


        public abstract void Dispose();

        public virtual void OnForcedRepaint() {}
        public virtual void OnEditorUpdate() {}
        public virtual void OnHierarchyChanged() {}
        
        public virtual void OnBindView() {}
        public virtual void OnUnbindView() {}
        public virtual void OnBindViewItem(HierarchyViewItem item) {}
        public virtual void OnUnbindViewItem(HierarchyViewItem item) {}

        public virtual void OnDragUpdated(DragUpdateInfo info) {}
        public virtual void OnDragEnded() {}

        public readonly struct DragUpdateInfo
        {
            public readonly HierarchyView HierarchyView;
            public readonly Vector2 PanelPosition;
            public readonly int InsertAtIndex;
            public readonly int TargetDepth;
            public readonly float LeftIndentation;
            public readonly bool SiblingVisible;

            public DragUpdateInfo(
                HierarchyView hierarchyView,
                Vector2 panelPosition,
                int insertAtIndex,
                int targetDepth,
                float leftIndentation,
                bool siblingVisible)
            {
                HierarchyView = hierarchyView;
                PanelPosition = panelPosition;
                InsertAtIndex = insertAtIndex;
                TargetDepth = targetDepth;
                LeftIndentation = leftIndentation;
                SiblingVisible = siblingVisible;
            }
        }
    }
}
