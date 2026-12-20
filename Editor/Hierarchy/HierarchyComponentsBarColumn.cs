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

                if (cell.Handler is not HierarchyGameObjectHandler handler) 
                    return;
                var go = handler.GetGameObject(cell.Node);
                bool hasGO = go;
                if (!hasGO)
                    return;

                cell.IsDefaultValue = false; // force cell to be always visible

                ComponentsBar componentsBar;
                if (cell.childCount == 0)
                    cell.Add(componentsBar = new ComponentsBar());
                else
                    componentsBar = (ComponentsBar)cell[0];

                ComponentsTempList.Clear();
                go.GetComponents(ComponentsTempList);
                componentsBar.Bind(ComponentsTempList);
                componentsBar.style.display = DisplayStyle.Flex;
                componentsBar.EnableInClassList("components-bar-always-visible", prefs.componentsBarVisibility == SmartToolsPrefs.Hierarchy.ComponentsBarVisibility.AlwaysVisible);
            };
        }
    }
}
