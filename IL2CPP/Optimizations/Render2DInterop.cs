using System;
using System.Collections.Generic;
#if BEPINEX6_PRE1
using UnhollowerBaseLib;
#else
using Il2CppInterop.Runtime.InteropTypes;
#endif
using UnityEngine;

namespace OptiBep
{
    // Runtime-specific component access for Render2DOptimizer, which is shared verbatim with Mono.
    internal static class Render2DInterop
    {
        private static readonly List<MonoBehaviour> Buffer = new List<MonoBehaviour>();
        private static readonly Dictionary<string, Type> Proxies = new Dictionary<string, Type>();

        // Returns a shared list that stays valid until the next call.
        internal static List<MonoBehaviour> GetBehaviours(Camera camera)
        {
            Buffer.Clear();
            var found = camera.GetComponents<MonoBehaviour>();
            if (found == null) return Buffer;
            for (int i = 0; i < found.Length; i++)
                Buffer.Add(found[i]);
            return Buffer;
        }

        // Interop can hand components back wrapped as plain MonoBehaviour. Rebuild the
        // game's derived proxy so OnRenderImage and its fields are visible to reflection.
        internal static object ResolveTarget(MonoBehaviour behaviour, out Type type)
        {
            type = behaviour.GetType();
            if (type != typeof(MonoBehaviour)) return behaviour;
            try
            {
                Type proxy = FindProxy(behaviour.GetIl2CppType().FullName);
                if (proxy == null || !typeof(Il2CppObjectBase).IsAssignableFrom(proxy)) return behaviour;
                object derived = Activator.CreateInstance(proxy, behaviour.Pointer);
                type = proxy;
                return derived;
            }
            catch
            {
                return behaviour;
            }
        }

        private static Type FindProxy(string il2cppName)
        {
            if (string.IsNullOrEmpty(il2cppName)) return null;
            Type proxy;
            if (Proxies.TryGetValue(il2cppName, out proxy)) return proxy;
            // Newer interop generators prefix game namespaces (or the global namespace) with Il2Cpp.
            proxy = ReflectionUtil.FindType(il2cppName) ??
                ReflectionUtil.FindType("Il2Cpp" + il2cppName) ??
                ReflectionUtil.FindType("Il2Cpp." + il2cppName);
            Proxies[il2cppName] = proxy;
            return proxy;
        }
    }
}
