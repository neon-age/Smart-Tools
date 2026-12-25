using System.Collections.Generic;
using Unity.Hierarchy;
using Unity.Hierarchy.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace Neonage.SmartTools
{
    [NoAutoStaticsCleanup]
    static class HierarchyComponentsBarColumn
    {
        const string ColumnId = "SmartHierarchyComponents";

        static List<Component> ComponentsTempList = new();

        [HierarchyViewColumnDescriptor(ColumnId)]
        static void CreateColumnDescriptor(HierarchyViewColumnDescriptor desc)
        {
            desc.Title = "Components";
            desc.DefaultPriority = 100;
            desc.DefaultWidth = 128;
        }

        [HierarchyViewCellDescriptor(ColumnId, typeof(HierarchyGameObjectHandler))]
        static void CreateCellDescriptor(HierarchyViewCellDescriptor desc)
        {
            desc.ClearCellContent = false;
            desc.BindCell = cell =>
            {
                var prefs = SmartToolsPrefs.Instance.hierarchy;

                cell.IsDefaultValue = false; // force cell to be always visible

                var componentsBar = cell.Q<ComponentsBar>();
                if (componentsBar != null)
                    componentsBar.style.display = DisplayStyle.None;

                if (cell.Handler is not HierarchyGameObjectHandler handler) 
                    return;
                var go = handler.GetGameObject(cell.Node);
                bool hasGO = go;
                if (!hasGO)
                    return;

                if (componentsBar == null)
                    cell.Add(componentsBar = new ComponentsBar());

                ComponentsTempList.Clear();
                go.GetComponents(ComponentsTempList);
                componentsBar.Bind(ComponentsTempList);
                componentsBar.style.display = DisplayStyle.Flex;
                componentsBar.EnableInClassList("components-bar-always-visible", prefs.componentsBarVisibility == SmartToolsPrefs.Hierarchy.ComponentsBarVisibility.AlwaysVisible);
            };
        }
    }
}
