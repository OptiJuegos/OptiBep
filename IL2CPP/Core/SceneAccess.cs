using System;
using System.Reflection;
using UnityEngine.SceneManagement;

namespace OptiBep
{
    internal struct SceneSnapshot
    {
        public readonly object Identity;
        public readonly string Name;
        public readonly int Count;
        public SceneSnapshot(object identity, string name, int count)
        { Identity = identity; Name = name; Count = count; }
    }

    internal static class SceneAccess
    {
        // Unity 6000.4 changed Scene.handle from int to SceneHandle. Do not emit
        // a reference to either getter signature; retain the boxed native key.
        private static readonly PropertyInfo Handle = typeof(Scene).GetProperty("handle");
        private static readonly FieldInfo HandleField = typeof(Scene).GetField("m_Handle", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly PropertyInfo HandleProxy = typeof(Scene).GetProperty("m_Handle", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly PropertyInfo Name = typeof(Scene).GetProperty("name");
        private static readonly PropertyInfo Count = typeof(SceneManager).GetProperty("sceneCount");

        public static bool TryGetActive(out SceneSnapshot snapshot)
        {
            snapshot = new SceneSnapshot();
            try
            {
                object scene = SceneManager.GetActiveScene();
                object identity = Read(Handle, scene) ?? Read(HandleField, scene) ?? Read(HandleProxy, scene);
                if (identity == null) return false;
                object count = Read(Count, null);
                snapshot = new SceneSnapshot(identity, Read(Name, scene) as string ?? string.Empty, count is int ? (int)count : -1);
                return true;
            }
            catch { return false; }
        }

        private static object Read(MemberInfo member, object target)
        {
            try
            {
                PropertyInfo property = member as PropertyInfo;
                if (property != null) return property.GetValue(target, null);
                FieldInfo field = member as FieldInfo;
                return field == null ? null : field.GetValue(target);
            }
            catch { return null; }
        }
    }
}
