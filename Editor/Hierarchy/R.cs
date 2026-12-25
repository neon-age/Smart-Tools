using System;
using System.Reflection;
using Unity.Hierarchy;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UIElements;
using VE = UnityEngine.UIElements.VisualElement;

namespace Neonage.SmartTools
{
    [NoAutoStaticsCleanup]
    internal static partial class R
    {
        const BindingFlags AnyFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

        static readonly Assembly UIElementsControlsAssembly = typeof(BaseListViewController).Assembly;
        static readonly Assembly HierarchyAssembly = typeof(HierarchyViewItem).Assembly;
        static readonly string UnityEngine_UIElements_HierarchyV2_Namespace = "UnityEngine.UIElements.HierarchyV2";
        static readonly string Unity_Hierarchy_Namespace = "Unity.Hierarchy";
        static readonly object[] Args1 = new object[1];

        [NoAutoStaticsCleanup]
        public static partial class VisualElement
        {
            public static Type Type => typeof(VE);
            public static readonly PropertyInfo transformData = Type.GetProperty("transformData", BindingFlags.Instance | BindingFlags.NonPublic);
            public static readonly PropertyInfo isLayoutManual = Type.GetProperty("isLayoutManual", BindingFlags.Instance | BindingFlags.NonPublic);

            public static Wrapper Wrap(VE obj) => new() { obj = obj };
            [NoAutoStaticsCleanup]
            public struct Wrapper
            {
                public VE obj;
                public delegate ref Rect GetManualLayoutDelegate(VE element);
                static readonly GetManualLayoutDelegate GetManualLayoutByRef = (GetManualLayoutDelegate)Delegate.CreateDelegate(
                    typeof(GetManualLayoutDelegate),
                    Type.GetProperty("manualLayout", BindingFlags.Instance | BindingFlags.NonPublic).GetGetMethod(true)
                );
                public ref Rect manualLayout => ref GetManualLayoutByRef.Invoke(obj);
                public bool isLayoutManual 
                { 
                    get => (bool)R.VisualElement.isLayoutManual.GetValue(obj);
                    set => R.VisualElement.isLayoutManual.SetValue(obj, value);
                }
            }
        }

        [NoAutoStaticsCleanup]
        public static partial class HandleDragAndDropArgs
        {
            public static Type Type => typeof(UnityEngine.UIElements.HandleDragAndDropArgs);
            public static readonly FieldInfo position = Type.GetField("<position>k__BackingField", AnyFlags);
        }
        
        [NoAutoStaticsCleanup]
        public static partial class HierarchyViewDragHandler
        {
            public static readonly Type Type = HierarchyAssembly.GetType($"{Unity_Hierarchy_Namespace}.HierarchyViewDragHandler");
            public static readonly FieldInfo m_LeftIndentation = Type.GetField("m_LeftIndentation", AnyFlags);
            public static readonly FieldInfo m_SiblingBottom = Type.GetField("m_SiblingBottom", AnyFlags);
            public static readonly FieldInfo m_DragHoverBar = Type.GetField("m_DragHoverBar", AnyFlags);
            public static readonly FieldInfo m_DragHoverSiblingMarker = Type.GetField("m_DragHoverSiblingMarker", AnyFlags);
            public static readonly FieldInfo m_LastDragPosition = Type.GetField("m_LastDragPosition", AnyFlags);
        }
        
        [NoAutoStaticsCleanup]
        public static partial class CollectionView
        {
            public static readonly Type Type = UIElementsControlsAssembly.GetType($"{UnityEngine_UIElements_HierarchyV2_Namespace}.CollectionView");
            public static readonly PropertyInfo fixedItemHeight = Type.GetProperty("fixedItemHeight", BindingFlags.Public | BindingFlags.Instance);
            public static readonly MethodInfo RefreshItems = Type.GetMethod("RefreshItems", BindingFlags.Public | BindingFlags.Instance);
            public static readonly FieldInfo dragAndDropUpdate = Type.GetField("dragAndDropUpdate", AnyFlags);
            public static readonly FieldInfo handleDrop = Type.GetField("handleDrop", AnyFlags);
            public static readonly PropertyInfo itemsSource = Type.GetProperty("itemsSource", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            public static readonly MethodInfo GetRootElementForIndex = Type.GetMethod("GetRootElementForIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(int) }, null);

            public static Wrapper Wrap(VE obj) => new() { obj = obj };
            public struct Wrapper
            {
                public VE obj;
                public float fixedItemHeight 
                { 
                    get => (float)CollectionView.fixedItemHeight.GetValue(obj); 
                    set => CollectionView.fixedItemHeight.SetValue(obj, value); 
                }
                public void RefreshItems(bool forceBindItem = true) { Args1[0] = forceBindItem; CollectionView.RefreshItems.Invoke(obj, Args1); }
            }
        }
        [NoAutoStaticsCleanup]
        public static partial class HierarchyView
        {
            public static readonly Type Type = typeof(Unity.Hierarchy.HierarchyView);
            public static readonly PropertyInfo ListViewLayoutConfiguration = Type.GetProperty("ListViewLayoutConfiguration", BindingFlags.NonPublic | BindingFlags.Instance);
            public static readonly FieldInfo m_CollectionView = Type.GetField("m_CollectionView", BindingFlags.Instance | BindingFlags.NonPublic);
            public static readonly FieldInfo m_DragHandler = Type.GetField("m_DragHandler", BindingFlags.Instance | BindingFlags.NonPublic);

            public static Wrapper Wrap(Unity.Hierarchy.HierarchyView obj) => new() { obj = obj };
            public struct Wrapper
            {
                public Unity.Hierarchy.HierarchyView obj;
                public static implicit operator Unity.Hierarchy.HierarchyView(Wrapper w) => w.obj;
                public MultiColumnLayoutConfiguration.Wrapper ListViewLayoutConfiguration 
                { 
                    get => MultiColumnLayoutConfiguration.Wrap(HierarchyView.ListViewLayoutConfiguration.GetValue(obj)); 
                }
            }
        }   
        [NoAutoStaticsCleanup]
        public static partial class MultiColumnLayoutConfiguration
        {
            public static readonly Type Type = UIElementsControlsAssembly.GetType($"{UnityEngine_UIElements_HierarchyV2_Namespace}.MultiColumnLayoutConfiguration");
            public static readonly PropertyInfo columns = Type.GetProperty("columns", BindingFlags.Public | BindingFlags.Instance);

            public static Wrapper Wrap(object obj) => new() { obj = obj };
            public struct Wrapper
            {
                public object obj;
                public Columns columns 
                { 
                    get => MultiColumnLayoutConfiguration.columns.GetValue(obj) as Columns; 
                    set => MultiColumnLayoutConfiguration.columns.SetValue(obj, value); 
                }
            }
        }  
    }
}
