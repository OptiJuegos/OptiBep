using System;
using System.Collections.Generic;
using UnityEngine;

namespace OptiBep
{
    // Runtime-specific component access for Render2DOptimizer, which is shared verbatim with IL2CPP.
    internal static class Render2DInterop
    {
        private static readonly List<MonoBehaviour> Buffer = new List<MonoBehaviour>();

        // Returns a shared list that stays valid until the next call.
        internal static List<MonoBehaviour> GetBehaviours(Camera camera)
        {
            Buffer.Clear();
            camera.GetComponents(Buffer);
            return Buffer;
        }

        internal static object ResolveTarget(MonoBehaviour behaviour, out Type type)
        {
            type = behaviour.GetType();
            return behaviour;
        }
    }
}
