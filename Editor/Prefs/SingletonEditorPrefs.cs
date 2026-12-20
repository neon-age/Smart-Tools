
using UnityEngine;
using UnityEditor;
using System.IO;
using Unity.Scripting.LifecycleManagement;

namespace Neonage.SmartTools
{
    internal abstract class SingletonEditorPrefs : ScriptableObject
    {
        public abstract string PrefsKey { get; }
        public abstract string AssetName { get; }
        public virtual string AssetExtension => "asset";

        public string LibraryPath => Path.Combine(Application.dataPath.Remove(Application.dataPath.Length - 7, 7), "Library", $"{AssetName}.{AssetExtension}");

        protected static T Load<T>(ref T instance) where T : SingletonEditorPrefs
        {
            if (instance)
                return instance;
            instance = CreateInstance<T>();

            string json;
            if (File.Exists(instance.LibraryPath))
                json = File.ReadAllText(instance.LibraryPath);
            else
                json = EditorPrefs.GetString(instance.PrefsKey);
            
            EditorJsonUtility.FromJsonOverwrite(json, instance);
            return instance;
        }

        protected static string Save<T>(T instance) where T : SingletonEditorPrefs
        {
            if (!instance)
                return default;
            var json = EditorJsonUtility.ToJson(instance, true);
            File.WriteAllText(instance.LibraryPath, json);
            EditorPrefs.SetString(instance.PrefsKey, json);
            return json;
        }
    }
}