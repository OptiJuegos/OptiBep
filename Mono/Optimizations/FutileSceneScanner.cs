using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace OptiBep
{
    // Inspects loaded Futile draw trees and Rain World room effects without touching
    // rendering, behaviour state or gameplay objects. Both runtimes use this code.
    internal sealed class FutileSceneScanner
    {
        private const int MaxNodes = 50000;
        private const int MaxStages = 32;
        private const int MaxCameras = 8;
        private const int MaxLeasers = 12000;
        private const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        internal sealed class Result
        {
            internal bool BackendLoaded;
            internal bool TreeAccessible;
            internal bool Truncated;
            internal string TreeError;
            internal int Stages;
            internal int Nodes;
            internal int Sprites;
            internal int Containers;
            internal int Labels;
            internal int ParticleSystems;
            internal int Cameras;
            internal int Rooms;
            internal int RoomDrawables;
            internal int CosmeticSprites;
            internal string CosmeticTypeSummary = "";
            internal int RoomEffects;
            internal int Lights;
            internal int CosmeticLights;
            internal int SpriteLeasers;
            internal int LeasedSprites;
            internal bool LayerDataAccessible;
            internal bool LayerTruncated;
            internal string LayerError;
            internal int TotalRenderLayers;
            internal int LiveRenderLayers;
            internal int CachedRenderLayers;
            internal int UniqueLayerMaterials;
            internal int UniqueLayerShaders;
            internal int UsedLayerAtlases;
            internal string TopLayerShaders = "";
            internal bool AtlasDataAccessible;
            internal bool AtlasTruncated;
            internal string AtlasError;
            internal int AtlasCount;
            internal int AtlasElements;
            internal int UniqueAtlasTextures;
            internal long AtlasRgba32EquivalentBytes;
            internal string TopAtlasTextures = "";
        }

        internal Result Scan()
        {
            Result result = new Result();
            Type futile = FindType("Futile");
            if (futile == null) return result;
            result.BackendLoaded = true;
            try { ScanTree(futile, result); }
            catch (Exception ex) { result.TreeError = ex.GetType().Name; }
            FutileRenderInventory.Scan(futile, result);
            try { ScanRainWorld(result); }
            catch { /* A scene transition may invalidate room objects. */ }
            return result;
        }

        private static Type FindType(string name)
        {
            return ReflectionUtil.FindType(name) ??
                ReflectionUtil.FindType("Il2Cpp" + name) ??
                ReflectionUtil.FindType("Il2Cpp." + name);
        }

        private static void ScanTree(Type futile, Result result)
        {
            Type container = FindType("FContainer");
            if (container == null) return;
            MethodInfo childCount = container.GetMethod("GetChildCount", AnyInstance,
                null, Type.EmptyTypes, null);
            MethodInfo childAt = container.GetMethod("GetChildAt", AnyInstance,
                null, new Type[] { typeof(int) }, null);
            MethodInfo stageCount = futile.GetMethod("GetStageCount", AnyStatic,
                null, Type.EmptyTypes, null);
            MethodInfo stageAt = futile.GetMethod("GetStageAt", AnyStatic,
                null, new Type[] { typeof(int) }, null);
            if (childCount == null || childAt == null || stageCount == null || stageAt == null) return;
            int totalStages = Convert.ToInt32(stageCount.Invoke(null, null));
            result.TreeAccessible = true;
            int stageLimit = Math.Min(Math.Max(totalStages, 0), MaxStages);
            if (totalStages > stageLimit) result.Truncated = true;

            Type sprite = FindType("FSprite");
            Type label = FindType("FLabel");
            Type particle = FindType("FParticleSystem");
            Stack<object> pending = new Stack<object>();
            HashSet<object> visited = new HashSet<object>();
            for (int i = 0; i < stageLimit; i++)
            {
                object stage;
                try { stage = stageAt.Invoke(null, new object[] { i }); }
                catch { continue; }
                if (stage == null) continue;
                result.Stages++;
                pending.Push(stage);
            }

            while (pending.Count > 0)
            {
                if (result.Nodes >= MaxNodes) { result.Truncated = true; break; }
                object node = pending.Pop();
                if (node == null || !visited.Add(node)) continue;
                result.Nodes++;
                if (sprite != null && sprite.IsInstanceOfType(node)) result.Sprites++;
                if (label != null && label.IsInstanceOfType(node)) result.Labels++;
                if (particle != null && particle.IsInstanceOfType(node)) result.ParticleSystems++;
                if (!container.IsInstanceOfType(node)) continue;
                result.Containers++;
                int count;
                try { count = Convert.ToInt32(childCount.Invoke(node, null)); }
                catch { continue; }
                // Hard stop for malformed or excessively large custom collections.
                int limit = Math.Min(Math.Max(count, 0), MaxNodes);
                if (count > limit) result.Truncated = true;
                for (int i = 0; i < limit; i++)
                {
                    try
                    {
                        object child = childAt.Invoke(node, new object[] { i });
                        if (child != null) pending.Push(child);
                    }
                    catch { /* A node may be removed during the scan. */ }
                }
            }
        }

        private static void ScanRainWorld(Result result)
        {
            Type rootType = FindType("RainWorld");
            if (rootType == null) return;
            Type cosmeticType = FindType("CosmeticSprite");
            UnityEngine.Object[] roots = ReflectionUtil.FindObjects(rootType);
            HashSet<object> rooms = new HashSet<object>();
            Dictionary<string, int> cosmeticKinds = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < roots.Length && i < 4; i++)
            {
                object manager = Read(roots[i], "processManager");
                object loop = Read(manager, "currentMainLoop");
                if (loop == null || loop.GetType().Name.IndexOf("RainWorldGame",
                    StringComparison.OrdinalIgnoreCase) < 0) continue;
                IEnumerable cameras = Read(loop, "cameras") as IEnumerable;
                if (cameras == null) continue;
                foreach (object camera in cameras)
                {
                    if (camera == null) continue;
                    if (result.Cameras >= MaxCameras) { result.Truncated = true; break; }
                    result.Cameras++;
                    object leasers = Read(camera, "spriteLeasers");
                    result.SpriteLeasers += Count(leasers);
                    IEnumerable enumerable = leasers as IEnumerable;
                    if (enumerable != null)
                    {
                        int visited = 0;
                        foreach (object lease in enumerable)
                        {
                            if (++visited > MaxLeasers) { result.Truncated = true; break; }
                            result.LeasedSprites += Count(Read(lease, "sprites"));
                        }
                    }
                    object room = Read(camera, "room");
                    if (room == null || !rooms.Add(room)) continue;
                    result.Rooms++;
                    object drawables = Read(room, "drawableObjects");
                    result.RoomDrawables += Count(drawables);
                    IEnumerable drawableNodes = drawables as IEnumerable;
                    if (cosmeticType != null && drawableNodes != null)
                    {
                        int examined = 0;
                        foreach (object item in drawableNodes)
                        {
                            if (++examined > MaxLeasers) { result.Truncated = true; break; }
                            if (item != null && cosmeticType.IsInstanceOfType(item))
                            {
                                result.CosmeticSprites++;
                                string kind = item.GetType().Name;
                                int previous;
                                cosmeticKinds.TryGetValue(kind, out previous);
                                cosmeticKinds[kind] = previous + 1;
                            }
                        }
                    }
                    result.Lights += Count(Read(room, "lightSources"));
                    result.CosmeticLights += Count(Read(room, "cosmeticLightSources"));
                    result.RoomEffects += Count(Read(Read(room, "roomSettings"), "effects"));
                }
            }
            // Produce a stable, bounded summary; never retain live game objects.
            List<KeyValuePair<string, int>> ranking =
                new List<KeyValuePair<string, int>>(cosmeticKinds);
            ranking.Sort(delegate(KeyValuePair<string, int> left, KeyValuePair<string, int> right)
            {
                int countOrder = right.Value.CompareTo(left.Value);
                return countOrder != 0 ? countOrder : String.CompareOrdinal(left.Key, right.Key);
            });
            List<string> summary = new List<string>();
            for (int i = 0; i < ranking.Count && i < 5; i++)
                summary.Add(ranking[i].Key + ": " + ranking[i].Value);
            result.CosmeticTypeSummary = String.Join(", ", summary.ToArray());
        }

        private static object Read(object target, string member)
        {
            if (target == null) return null;
            try { return ReflectionUtil.GetMember(target, member); }
            catch { return null; }
        }

        private static int Count(object collection)
        {
            if (collection == null) return 0;
            ICollection list = collection as ICollection;
            if (list != null) return list.Count;
            object count = Read(collection, "Count") ?? Read(collection, "Length");
            try { return count == null ? 0 : Math.Max(0, Convert.ToInt32(count)); }
            catch { return 0; }
        }
    }
}
