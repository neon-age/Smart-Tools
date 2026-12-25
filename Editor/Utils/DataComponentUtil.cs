using System;
using System.Reflection;
using Unity.Scripting.LifecycleManagement;
using Object = UnityEngine.Object;

namespace Neonage.SmartTools
{
    [NoAutoStaticsCleanup]
    public static class DataComponentUtil
    {
        static readonly Func<Object, bool> _IsDataComponentWrapper;
        static readonly Func<Object, Type> _GetDataComponentType;
        static readonly Func<Object, string> _GetDataComponentName;

        static DataComponentUtil()
        {
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

            var isWrapperMethod = typeof(Object).GetMethod("IsDataComponentWrapper", Flags);
            if (isWrapperMethod != null)
                _IsDataComponentWrapper = (Func<Object, bool>)Delegate.CreateDelegate(typeof(Func<Object, bool>), isWrapperMethod);

            var getTypeMethod = typeof(Object).GetMethod("GetDataComponentType", Flags);
            if (getTypeMethod != null)
                _GetDataComponentType = (Func<Object, Type>)Delegate.CreateDelegate(typeof(Func<Object, Type>), getTypeMethod);

            var getNameMethod = typeof(Object).GetMethod("GetDataComponentName", Flags);
            if (getNameMethod != null)
                _GetDataComponentName = (Func<Object, string>)Delegate.CreateDelegate(typeof(Func<Object, string>), getNameMethod);
        }

        public static bool IsDataComponentWrapper(Object obj) => _IsDataComponentWrapper != null && _IsDataComponentWrapper(obj);
        public static Type GetDataComponentType(Object obj) =>_GetDataComponentType == null ? null : _GetDataComponentType(obj);
        public static string GetDataComponentName(Object obj) => _GetDataComponentName == null ? string.Empty : _GetDataComponentName(obj);
    }
}