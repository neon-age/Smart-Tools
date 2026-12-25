
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Neonage.SmartTools
{
    internal class ComponentsBar : VisualElement
    {
        List<Button> elements = new();

        public ComponentsBar()
        {
        }

        static void OnClick(ClickEvent evt)
        {
            var component = (UnityEngine.Object)(evt.target as VisualElement).userData;
            if (DataComponentUtil.IsDataComponentWrapper(component))
                return;
            // TODO: custom popup window
            EditorUtility.OpenPropertyEditor(component);
        }

        public void Bind(List<Component> components)
        {
            this.Clear();
            var elementsCount = elements.Count;
            var componentsCount = components.Count;

            if (elementsCount < componentsCount)
            {
                for (int i = elementsCount; i < componentsCount; i++)
                {
                    var element = new Button();
                    element.Q<TextElement>().RemoveFromHierarchy();
                    element.ClearClassList();
                    element.RegisterCallback<ClickEvent>(OnClick);
                    elements.Add(element);
                }
            }
            
            this.Add(new VisualElement { style = { flexGrow = 1 }});
            
            for (int i = componentsCount - 1; i >= 0; i--)
            {
                var component = components[i];
                var element = elements[i];
                if (!component)
                    continue;
                if (component is ParticleSystemRenderer)
                    continue;
                if (component.hideFlags == HideFlags.HideInInspector)
                    continue;
                var type = component.GetType();
                var isDataComponent = DataComponentUtil.IsDataComponentWrapper(component);
                element.userData = component;
                element.tooltip = isDataComponent ? DataComponentUtil.GetDataComponentName(component) : ObjectNames.GetInspectorTitle(component).Replace(" (Script)", "");
                var componentContent = isDataComponent ? EditorGUIUtility.IconContent("DataComponent Icon") : EditorGUIUtility.ObjectContent(component, type);
                element.iconImage = (Texture2D)componentContent.image;
                this.Add(element);
            }
        }
    }
}